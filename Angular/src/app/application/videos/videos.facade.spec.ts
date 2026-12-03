import { TestBed } from '@angular/core/testing';
import { ApiError } from '@application/common/api-error';
import { PagedResult } from '@domain/common/paged-result';
import { VideoDetails } from '@domain/videos/video-details';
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
    commentCount: 0,
    createdAt: new Date('2026-12-01T00:00:00Z'),
    updatedAt: null,
    owner: { userId: 'user-1', displayName: 'Ada' },
    game: null,
    tags: [],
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
  delete = vi.fn<VideoRepository['delete']>();
}
