import {
  toCommentPage,
  toLikeResult,
  toVideoComment,
  toVideoDetails,
  toVideoSortValue,
  toVideoStatus,
  toVideoSummary,
  toVideoUploadTicket,
  toVideoVisibility,
} from './video.mapper';

const DETAILS_CONTRACT = {
  publicId: '11111111-1111-1111-1111-111111111111',
  title: 'Speedrun finish',
  description: null,
  videoUrl: 'https://cdn/video.mp4',
  thumbnailUrl: 'https://cdn/thumb.jpg',
  previewUrl: null,
  durationSeconds: 0,
  sizeBytes: 2048,
  status: 2,
  visibility: 2,
  viewCount: 10,
  likeCount: 2,
  likedByMe: true,
  commentCount: 1,
  createdAt: '2026-01-02T03:04:05Z',
  updatedAt: null,
  owner: {
    userId: 'user-1',
    displayName: 'Ada',
    profileImageUrl: 'https://cdn/ada.png',
    followedByMe: true,
    followerCount: 7,
  },
  game: { id: 4, name: 'Hades II' },
  tags: [{ id: 1, name: 'speedrun' }],
};

describe('video mappers', () => {
  it('maps numeric status values to string unions', () => {
    expect(toVideoStatus(0)).toBe('pending-upload');
    expect(toVideoStatus(1)).toBe('processing');
    expect(toVideoStatus(2)).toBe('ready');
    expect(toVideoStatus(3)).toBe('failed');
  });

  it('does not unlock playback for an unknown status', () => {
    expect(toVideoStatus(99)).toBe('failed');
  });

  it('maps numeric visibility values', () => {
    expect(toVideoVisibility(1)).toBe('public');
    expect(toVideoVisibility(2)).toBe('private');
  });

  it('maps sort labels to the API numeric values', () => {
    expect(toVideoSortValue('newest')).toBe(0);
    expect(toVideoSortValue('oldest')).toBe(1);
    expect(toVideoSortValue('most-viewed')).toBe(2);
    expect(toVideoSortValue('most-liked')).toBe(3);
    expect(toVideoSortValue(undefined)).toBe(0);
  });

  it('maps a list item and parses its date', () => {
    const summary = toVideoSummary({
      publicId: 'pub-1',
      title: 'Clip',
      thumbnailUrl: 'https://cdn/thumb.jpg',
      durationSeconds: 65,
      viewCount: 5,
      likeCount: 1,
      commentCount: 0,
      createdAt: '2026-05-06T07:08:09Z',
      visibility: 2,
      ownerDisplayName: 'Grace',
      ownerProfileImageUrl: 'https://cdn/grace.png',
    });

    expect(summary.publicId).toBe('pub-1');
    expect(summary.createdAt).toBeInstanceOf(Date);
    expect(summary.createdAt.toISOString()).toBe('2026-05-06T07:08:09.000Z');
    expect(summary.visibility).toBe('private');
    expect(summary.ownerProfileImageUrl).toBe('https://cdn/grace.png');
    expect(summary.ownerDisplayName).toBe('Grace');
  });

  it('maps details with a numeric status, owner, game, and tags', () => {
    const details = toVideoDetails(DETAILS_CONTRACT);

    expect(details.status).toBe('ready');
    expect(details.visibility).toBe('private');
    expect(details.description).toBeNull();
    expect(details.updatedAt).toBeNull();
    expect(details.owner).toEqual({
      userId: 'user-1',
      displayName: 'Ada',
      profileImageUrl: 'https://cdn/ada.png',
      followedByMe: true,
      followerCount: 7,
    });
    expect(details.game).toEqual({ id: 4, name: 'Hades II' });
    expect(details.tags).toEqual([{ id: 1, name: 'speedrun' }]);
    expect(details.createdAt).toBeInstanceOf(Date);
    expect(details.likedByMe).toBe(true);
  });

  it('maps a like result', () => {
    expect(toLikeResult({ liked: true, likeCount: 7 })).toEqual({
      liked: true,
      likeCount: 7,
    });
  });

  it('maps a comment and parses its dates', () => {
    const comment = toVideoComment({
      id: 9,
      content: 'GG!',
      createdAt: '2026-01-02T03:04:05Z',
      updatedAt: '2026-01-03T03:04:05Z',
      author: { userId: 'user-2', displayName: 'Grace', profileImageUrl: 'https://cdn/grace.png' },
    });

    expect(comment).toEqual({
      id: 9,
      content: 'GG!',
      createdAt: new Date('2026-01-02T03:04:05.000Z'),
      updatedAt: new Date('2026-01-03T03:04:05.000Z'),
      author: { userId: 'user-2', displayName: 'Grace', profileImageUrl: 'https://cdn/grace.png' },
    });
  });

  it('maps a comment page', () => {
    const page = toCommentPage({
      items: [
        {
          id: 1,
          content: 'First',
          createdAt: '2026-01-02T03:04:05Z',
          updatedAt: null,
          author: { userId: 'user-2', displayName: 'Grace', profileImageUrl: 'https://cdn/grace.png' },
        },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 21,
      totalPages: 2,
    });

    expect(page.items).toHaveLength(1);
    expect(page.items[0].updatedAt).toBeNull();
    expect(page.totalCount).toBe(21);
    expect(page.totalPages).toBe(2);
  });

  it('maps an upload ticket and parses every expiry date', () => {
    const ticket = toVideoUploadTicket({
      publicId: 'pub-2',
      video: {
        url: 'https://storage/bucket',
        fields: { key: 'videos/clip.mp4', policy: 'abc' },
        expiresAtUtc: '2026-01-02T03:19:05Z',
      },
      thumbnail: {
        url: 'https://storage/bucket',
        fields: { key: 'videos/thumb.jpg' },
        expiresAtUtc: '2026-01-02T03:19:05Z',
      },
      expiresAtUtc: '2026-01-02T03:19:05Z',
    });

    expect(ticket.publicId).toBe('pub-2');
    expect(ticket.video.fields).toEqual({ key: 'videos/clip.mp4', policy: 'abc' });
    expect(ticket.video.expiresAtUtc).toBeInstanceOf(Date);
    expect(ticket.expiresAtUtc.toISOString()).toBe('2026-01-02T03:19:05.000Z');
  });
});
