import { TestBed } from '@angular/core/testing';
import { ApiError } from '@application/common/api-error';
import { PagedResult } from '@domain/common/paged-result';
import { VideoDetails } from '@domain/videos/video-details';
import { VideoComment } from '@domain/videos/video-engagement';
import { VideoSummary } from '@domain/videos/video-summary';
import { VideoRepository } from './ports/video.repository';
import { VideosFacade } from './videos.facade';

describe('VideosFacade', () => {
  let facade: VideosFacade;
  let repository: FakeVideoRepository;

  beforeEach(() => {
    repository = new FakeVideoRepository();

    TestBed.configureTestingModule({
      providers: [{ provide: VideoRepository, useValue: repository }],
    });

    facade = TestBed.inject(VideosFacade);
  });

  it('loads the feed and clears the loading state', async () => {
    repository.getFeed.mockResolvedValue(page([summary('a'), summary('b')], 12));

    await facade.loadFeed({ page: 1, gameId: 7 });

    expect(repository.getFeed).toHaveBeenCalledWith({ page: 1, gameId: 7 });
    expect(facade.feed()?.items.map((item) => item.publicId)).toEqual(['a', 'b']);
    expect(facade.feedLoading()).toBe(false);
    expect(facade.feedError()).toBeNull();
  });

  it('ignores a stale feed response that resolves after a newer one', async () => {
    const slow = deferred<PagedResult<VideoSummary>>();
    const fast = deferred<PagedResult<VideoSummary>>();
    repository.getFeed.mockReturnValueOnce(slow.promise).mockReturnValueOnce(fast.promise);

    const first = facade.loadFeed({ search: 'old' });
    const second = facade.loadFeed({ search: 'new' });

    fast.resolve(page([summary('new')], 1));
    await second;
    slow.resolve(page([summary('old')], 1));
    await first;

    expect(facade.feed()?.items.map((item) => item.publicId)).toEqual(['new']);
    expect(facade.feedLoading()).toBe(false);
  });

  it('surfaces an API message and rethrows when the feed fails', async () => {
    const error = new ApiError(500, 'Feed is down');
    repository.getFeed.mockRejectedValue(error);

    await expect(facade.loadFeed()).rejects.toBe(error);

    expect(facade.feedError()).toBe('Feed is down');
    expect(facade.feedLoading()).toBe(false);
  });

  it('clears the previous detail before loading a new one', async () => {
    repository.getById.mockResolvedValueOnce(details('a')).mockResolvedValueOnce(details('b'));

    await facade.loadDetail('a');
    const pending = facade.loadDetail('b');

    expect(facade.detail()).toBeNull();

    await pending;
    expect(facade.detail()?.publicId).toBe('b');
  });

  it('keeps related clips empty when the optional request fails', async () => {
    repository.getRelated.mockRejectedValue(new ApiError(500, 'nope'));

    await facade.loadRelated('a');

    expect(facade.related()).toEqual([]);
  });

  it('refetches details after an update because the update response can be stale', async () => {
    repository.update.mockResolvedValue(details('a'));
    repository.getById.mockResolvedValue(details('a'));

    const input = {
      title: 'Updated',
      description: null,
      visibility: 'public' as const,
      gameId: null,
    };

    const result = await facade.updateVideo('a', input);

    expect(repository.update).toHaveBeenCalledWith('a', input);
    expect(repository.getById).toHaveBeenCalledWith('a');
    expect(result).toEqual(details('a'));
    expect(facade.detail()).toEqual(details('a'));
  });

  it('removes a deleted clip from the feed and the user library', async () => {
    repository.getFeed.mockResolvedValue(page([summary('a'), summary('b')], 2));
    repository.getMyVideos.mockResolvedValue(page([summary('a')], 1));
    repository.delete.mockResolvedValue(undefined);

    await facade.loadFeed();
    await facade.loadMine();
    await facade.deleteVideo('a');

    expect(repository.delete).toHaveBeenCalledWith('a');
    expect(facade.feed()?.items.map((item) => item.publicId)).toEqual(['b']);
    expect(facade.feed()?.totalCount).toBe(1);
    expect(facade.mine()?.items).toEqual([]);
    expect(facade.mine()?.totalCount).toBe(0);
  });

  it('appends a later feed page without duplicating clips', async () => {
    repository.getFeed
      .mockResolvedValueOnce(page([summary('a'), summary('b')], 3))
      .mockResolvedValueOnce(page([summary('b'), summary('c')], 3));

    await facade.loadFeed({ page: 1, pageSize: 12 });
    await facade.loadFeed({ page: 2, pageSize: 12 }, true);

    expect(facade.feed()?.items.map((item) => item.publicId)).toEqual(['a', 'b', 'c']);
    expect(facade.feed()?.totalCount).toBe(3);
  });

  it('appends a later mine page without duplicating clips', async () => {
    repository.getMyVideos
      .mockResolvedValueOnce(page([summary('a'), summary('b')], 3))
      .mockResolvedValueOnce(page([summary('b'), summary('c')], 3));

    await facade.loadMine({ page: 1, pageSize: 12 });
    await facade.loadMine({ page: 2, pageSize: 12 }, true);

    expect(facade.mine()?.items.map((item) => item.publicId)).toEqual(['a', 'b', 'c']);
    expect(facade.mine()?.totalCount).toBe(3);
  });

  it('optimistically toggles a like and applies the server result', async () => {
    repository.getFeed.mockResolvedValue(page([summary('a')], 1));
    repository.getById.mockResolvedValue({ ...details('a'), likeCount: 3 });
    const pending = deferred<{ liked: boolean; likeCount: number }>();
    repository.like.mockReturnValue(pending.promise);

    await facade.loadFeed();
    await facade.loadDetail('a');
    const toggling = facade.toggleLike('a');

    expect(facade.detail()?.likedByMe).toBe(true);
    expect(facade.detail()?.likeCount).toBe(4);
    expect(facade.feed()?.items[0].likeCount).toBe(4);

    pending.resolve({ liked: true, likeCount: 10 });
    await toggling;

    expect(repository.like).toHaveBeenCalledWith('a');
    expect(facade.detail()?.likedByMe).toBe(true);
    expect(facade.detail()?.likeCount).toBe(10);
    expect(facade.feed()?.items[0].likeCount).toBe(10);
  });

  it('rolls back an optimistic like when the request fails', async () => {
    repository.getById.mockResolvedValue({ ...details('a'), likeCount: 3 });
    const error = new ApiError(500, 'Like failed');
    repository.like.mockRejectedValue(error);

    await facade.loadDetail('a');

    await expect(facade.toggleLike('a')).rejects.toBe(error);

    expect(facade.detail()?.likedByMe).toBe(false);
    expect(facade.detail()?.likeCount).toBe(3);
  });

  it('appends comment pages without duplicating comments', async () => {
    repository.getComments.mockImplementation(async (_id, pageNumber) =>
      pageNumber === 1
        ? commentPage([comment(1), comment(2)], 3, 1, 2)
        : commentPage([comment(2), comment(3)], 3, 2, 2),
    );

    await facade.loadComments('a');
    expect(facade.commentsHasMore()).toBe(true);

    await facade.loadMoreComments('a');

    expect(facade.comments()?.items.map((item) => item.id)).toEqual([1, 2, 3]);
    expect(facade.commentsHasMore()).toBe(false);
  });

  it('creates a comment and syncs the comment count to the feed', async () => {
    repository.getFeed.mockResolvedValue(page([summary('a')], 1));
    repository.getById.mockResolvedValue(details('a'));
    repository.getComments.mockResolvedValue(commentPage([], 0, 1, 20));
    repository.createComment.mockResolvedValue(comment(5));

    await facade.loadFeed();
    await facade.loadDetail('a');
    await facade.loadComments('a');
    await facade.createComment('a', 'GG!');

    expect(repository.createComment).toHaveBeenCalledWith('a', { content: 'GG!' });
    expect(facade.comments()?.items.map((item) => item.id)).toEqual([5]);
    expect(facade.comments()?.totalCount).toBe(1);
    expect(facade.detail()?.commentCount).toBe(1);
    expect(facade.feed()?.items[0].commentCount).toBe(1);
  });

  it('replaces the thumbnail in the detail and synced summaries', async () => {
    const file = new File([], 'new-thumb.jpg', { type: 'image/jpeg' });
    repository.getFeed.mockResolvedValue(page([summary('a'), summary('b')], 2));
    repository.getById.mockResolvedValue(details('a'));
    repository.replaceThumbnail.mockResolvedValue({
      ...details('a'),
      thumbnailUrl: 'https://cdn.test/new-thumb.jpg',
    });

    await facade.loadFeed();
    await facade.loadDetail('a');
    await facade.replaceThumbnail('a', file);

    expect(repository.replaceThumbnail).toHaveBeenCalledWith('a', file);
    expect(facade.detail()?.thumbnailUrl).toBe('https://cdn.test/new-thumb.jpg');
    expect(facade.feed()?.items.map((item) => item.thumbnailUrl)).toEqual([
      'https://cdn.test/new-thumb.jpg',
      'https://cdn.test/b.jpg',
    ]);
  });

  it('deletes a comment and decrements the comment count', async () => {
    repository.getById.mockResolvedValue({ ...details('a'), commentCount: 1 });
    repository.getComments.mockResolvedValue(commentPage([comment(5)], 1, 1, 20));
    repository.deleteComment.mockResolvedValue(undefined);

    await facade.loadDetail('a');
    await facade.loadComments('a');
    await facade.deleteComment('a', 5);

    expect(repository.deleteComment).toHaveBeenCalledWith('a', 5);
    expect(facade.comments()?.items).toEqual([]);
    expect(facade.comments()?.totalCount).toBe(0);
    expect(facade.detail()?.commentCount).toBe(0);
  });
});

function summary(publicId: string): VideoSummary {
  return {
    publicId,
    title: `Clip ${publicId}`,
    thumbnailUrl: `https://cdn.test/${publicId}.jpg`,
    durationSeconds: 30,
    viewCount: 0,
    likeCount: 0,
    commentCount: 0,
    createdAt: new Date('2026-12-01T00:00:00Z'),
    visibility: 'public',
    ownerDisplayName: 'Ada',
    ownerProfileImageUrl: null,
  };
}

function details(publicId: string): VideoDetails {
  return {
    publicId,
    title: `Clip ${publicId}`,
    description: null,
    videoUrl: `https://cdn.test/${publicId}.mp4`,
    thumbnailUrl: `https://cdn.test/${publicId}.jpg`,
    previewUrl: null,
    durationSeconds: 30,
    sizeBytes: 1024,
    status: 'ready',
    visibility: 'public',
    viewCount: 0,
    likeCount: 0,
    likedByMe: false,
    commentCount: 0,
    createdAt: new Date('2026-12-01T00:00:00Z'),
    updatedAt: null,
    owner: {
      userId: 'user-1',
      displayName: 'Ada',
      profileImageUrl: null,
      followedByMe: false,
      followerCount: 0,
    },
    game: null,
    tags: [],
  };
}

function comment(id: number): VideoComment {
  return {
    id,
    content: `Comment ${id}`,
    createdAt: new Date('2026-12-01T00:00:00Z'),
    updatedAt: null,
    author: { userId: 'user-2', displayName: 'Grace', profileImageUrl: null },
  };
}

function commentPage(
  items: readonly VideoComment[],
  totalCount: number,
  pageNumber: number,
  pageSize: number,
): PagedResult<VideoComment> {
  return {
    items,
    page: pageNumber,
    pageSize,
    totalCount,
    totalPages: Math.max(1, Math.ceil(totalCount / pageSize)),
  };
}

function page<T>(items: readonly T[], totalCount: number): PagedResult<T> {
  return {
    items,
    page: 1,
    pageSize: 12,
    totalCount,
    totalPages: Math.max(1, Math.ceil(totalCount / 12)),
  };
}

function deferred<T>(): { promise: Promise<T>; resolve: (value: T) => void } {
  let resolve!: (value: T) => void;
  const promise = new Promise<T>((resolvePromise) => {
    resolve = resolvePromise;
  });

  return { promise, resolve };
}

class FakeVideoRepository extends VideoRepository {
  getFeed = vi.fn<VideoRepository['getFeed']>();
  getMyVideos = vi.fn<VideoRepository['getMyVideos']>();
  getById = vi.fn<VideoRepository['getById']>();
  getRelated = vi.fn<VideoRepository['getRelated']>();
  createUpload = vi.fn<VideoRepository['createUpload']>();
  completeUpload = vi.fn<VideoRepository['completeUpload']>();
  update = vi.fn<VideoRepository['update']>();
  replaceThumbnail = vi.fn<VideoRepository['replaceThumbnail']>();
  delete = vi.fn<VideoRepository['delete']>();
  like = vi.fn<VideoRepository['like']>();
  unlike = vi.fn<VideoRepository['unlike']>();
  getComments = vi.fn<VideoRepository['getComments']>();
  createComment = vi.fn<VideoRepository['createComment']>();
  updateComment = vi.fn<VideoRepository['updateComment']>();
  deleteComment = vi.fn<VideoRepository['deleteComment']>();
}
