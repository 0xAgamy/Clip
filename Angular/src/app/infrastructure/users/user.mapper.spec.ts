import {
  toFollowResult,
  toFollowStatus,
  toFollowUser,
  toUserProfile,
  toUserSession,
} from './user.mapper';

describe('user mappers', () => {
  it('maps a profile and parses its creation date', () => {
    const profile = toUserProfile({
      userId: 'user-1',
      displayName: 'Ada',
      email: 'ada@example.com',
      bio: 'Hello',
      profileImageUrl: 'https://cdn/avatar.png',
      createdAt: '2026-01-02T03:04:05Z',
      roles: ['USER'],
      followerCount: 3,
      followingCount: 2,
    });

    expect(profile).toEqual({
      userId: 'user-1',
      displayName: 'Ada',
      email: 'ada@example.com',
      bio: 'Hello',
      profileImageUrl: 'https://cdn/avatar.png',
      createdAt: new Date('2026-01-02T03:04:05.000Z'),
      roles: ['USER'],
      followerCount: 3,
      followingCount: 2,
    });
  });

  it('maps a null bio and avatar as nulls', () => {
    const profile = toUserProfile({
      userId: 'user-1',
      displayName: 'Ada',
      email: 'ada@example.com',
      bio: null,
      profileImageUrl: null,
      createdAt: '2026-01-02T03:04:05Z',
      roles: [],
      followerCount: 0,
      followingCount: 0,
    });

    expect(profile.bio).toBeNull();
    expect(profile.profileImageUrl).toBeNull();
  });

  it('maps a session and parses every date', () => {
    const session = toUserSession({
      deviceId: 'device-1',
      deviceName: 'Chrome on Linux',
      deviceType: 'desktop',
      createdAtUtc: '2026-01-02T03:04:05Z',
      lastUsedAtUtc: '2026-01-03T03:04:05Z',
      expiresAtUtc: '2026-02-02T03:04:05Z',
      isCurrent: true,
    });

    expect(session.createdAtUtc.toISOString()).toBe('2026-01-02T03:04:05.000Z');
    expect(session.lastUsedAtUtc.toISOString()).toBe('2026-01-03T03:04:05.000Z');
    expect(session.expiresAtUtc.toISOString()).toBe('2026-02-02T03:04:05.000Z');
    expect(session.isCurrent).toBe(true);
  });

  it('maps follow results and statuses', () => {
    expect(
      toFollowResult({ following: true, followerCount: 7, followingCount: 2 }),
    ).toEqual({ following: true, followerCount: 7, followingCount: 2 });
    expect(
      toFollowStatus({ following: false, followerCount: 0, followingCount: 0 }),
    ).toEqual({ following: false, followerCount: 0, followingCount: 0 });
  });

  it('maps a follow user and parses the followed-at date', () => {
    const entry = toFollowUser({
      userId: 'user-2',
      displayName: 'Grace',
      bio: null,
      profileImageUrl: null,
      followedAt: '2026-01-02T03:04:05Z',
      followedByMe: true,
    });

    expect(entry).toEqual({
      userId: 'user-2',
      displayName: 'Grace',
      bio: null,
      profileImageUrl: null,
      followedAt: new Date('2026-01-02T03:04:05.000Z'),
      followedByMe: true,
    });
  });
});
