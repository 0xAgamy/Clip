import { signal, Signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthFacade } from '@application/auth/auth.facade';
import { AuthUser } from '@domain/auth/auth-user';
import { FollowUser } from '@domain/users/user-follow';
import { UserProfile } from '@domain/users/user-profile';
import { UserSession } from '@domain/users/user-session';
import { UserRepository } from './ports/user.repository';
import { UsersFacade } from './users.facade';

function profile(overrides: Partial<UserProfile> = {}): UserProfile {
  return {
    userId: 'user-1',
    displayName: 'Ada',
    email: 'ada@example.com',
    bio: null,
    profileImageUrl: null,
    createdAt: new Date('2026-01-02T03:04:05Z'),
    roles: ['USER'],
    followerCount: 0,
    followingCount: 0,
    ...overrides,
  };
}

function followUser(userId: string, overrides: Partial<FollowUser> = {}): FollowUser {
  return {
    userId,
    displayName: `User ${userId}`,
    bio: null,
    profileImageUrl: null,
    followedAt: new Date('2026-01-02T03:04:05Z'),
    followedByMe: false,
    ...overrides,
  };
}

function session(deviceId: string, overrides: Partial<UserSession> = {}): UserSession {
  return {
    deviceId,
    deviceName: 'Chrome on Linux',
    deviceType: 'desktop',
    createdAtUtc: new Date('2026-01-02T03:04:05Z'),
    lastUsedAtUtc: new Date('2026-01-03T03:04:05Z'),
    expiresAtUtc: new Date('2026-02-02T03:04:05Z'),
    isCurrent: deviceId === 'device-a',
    ...overrides,
  };
}

describe('UsersFacade', () => {
  let facade: UsersFacade;
  let repository: FakeUserRepository;
  let auth: {
    applyProfileUpdate: ReturnType<typeof vi.fn<AuthFacade['applyProfileUpdate']>>;
    logoutAll: ReturnType<typeof vi.fn<AuthFacade['logoutAll']>>;
    user: Signal<AuthUser | null>;
  };

  beforeEach(() => {
    repository = new FakeUserRepository();
    auth = {
      applyProfileUpdate: vi.fn<AuthFacade['applyProfileUpdate']>(),
      logoutAll: vi.fn<AuthFacade['logoutAll']>().mockResolvedValue(undefined),
      user: signal<AuthUser | null>({
        id: 'user-1',
        displayName: 'Ada',
        email: 'ada@example.com',
        roles: ['USER'],
        profileImageUrl: null,
      }),
    };

    TestBed.configureTestingModule({
      providers: [
        { provide: UserRepository, useValue: repository },
        { provide: AuthFacade, useValue: auth },
      ],
    });

    facade = TestBed.inject(UsersFacade);
  });

  it('loads the profile and applies it to the auth user', async () => {
    const loaded = profile({ displayName: 'Grace', profileImageUrl: 'https://img/a.png' });
    repository.getProfile.mockResolvedValue(loaded);

    const result = await facade.loadProfile();

    expect(result).toEqual(loaded);
    expect(facade.profile()).toEqual(loaded);
    expect(facade.profileLoading()).toBe(false);
    expect(auth.applyProfileUpdate).toHaveBeenCalledWith(loaded);
  });

  it('applies profile updates and avatar changes to the auth user', async () => {
    const updated = profile({ displayName: 'Grace Hopper' });
    const withAvatar = profile({
      displayName: 'Grace Hopper',
      profileImageUrl: 'https://img/b.png',
    });
    const withoutAvatar = profile({ displayName: 'Grace Hopper' });
    repository.updateProfile.mockResolvedValue(updated);
    repository.uploadAvatar.mockResolvedValue(withAvatar);
    repository.deleteAvatar.mockResolvedValue(withoutAvatar);

    await facade.updateProfile({ displayName: ' Grace Hopper ', bio: null });
    expect(repository.updateProfile).toHaveBeenCalledWith({
      displayName: ' Grace Hopper ',
      bio: null,
    });
    expect(facade.profile()).toEqual(updated);

    const file = new File([], 'avatar.png', { type: 'image/png' });
    await facade.uploadAvatar(file);
    expect(facade.profile()).toEqual(withAvatar);

    await facade.deleteAvatar();
    expect(facade.profile()).toEqual(withoutAvatar);
    expect(auth.applyProfileUpdate).toHaveBeenCalledTimes(3);
  });

  it('changes the password through the repository', async () => {
    repository.changePassword.mockResolvedValue(undefined);

    await facade.changePassword({
      currentPassword: 'old-secret',
      newPassword: 'new-secret',
    });

    expect(repository.changePassword).toHaveBeenCalledWith({
      currentPassword: 'old-secret',
      newPassword: 'new-secret',
    });
  });

  it('loads sessions and removes a revoked session locally', async () => {
    repository.getSessions.mockResolvedValue([session('device-a'), session('device-b')]);
    repository.revokeSession.mockResolvedValue(undefined);

    await facade.loadSessions();
    expect(facade.sessions()?.map((item) => item.deviceId)).toEqual(['device-a', 'device-b']);

    await facade.revokeSession('device-b');

    expect(repository.revokeSession).toHaveBeenCalledWith('device-b');
    expect(facade.sessions()?.map((item) => item.deviceId)).toEqual(['device-a']);
  });

  it('revoke-all delegates to auth logout and clears local state', async () => {
    repository.getProfile.mockResolvedValue(profile());
    repository.getSessions.mockResolvedValue([session('device-a')]);

    await facade.loadProfile();
    await facade.loadSessions();
    await facade.revokeAllSessions();

    expect(auth.logoutAll).toHaveBeenCalledTimes(1);
    expect(facade.sessions()).toEqual([]);
    expect(facade.profile()).toBeNull();
  });

  it('patches followedByMe in loaded follower lists after following', async () => {
    repository.getFollowers.mockResolvedValue({
      items: [followUser('user-2')],
      page: 1,
      pageSize: 20,
      totalCount: 1,
      totalPages: 1,
    });
    repository.follow.mockResolvedValue({
      following: true,
      followerCount: 5,
      followingCount: 1,
    });

    await facade.loadFollowers('user-1');
    const result = await facade.follow('user-2');

    expect(repository.follow).toHaveBeenCalledWith('user-2');
    expect(result.following).toBe(true);
    expect(facade.followers()?.items[0].followedByMe).toBe(true);
  });

  it('removes the row from the own following list after unfollowing', async () => {
    repository.getFollowing.mockResolvedValue({
      items: [followUser('user-2', { followedByMe: true })],
      page: 1,
      pageSize: 20,
      totalCount: 1,
      totalPages: 1,
    });
    repository.unfollow.mockResolvedValue({
      following: false,
      followerCount: 4,
      followingCount: 0,
    });

    await facade.loadFollowing('user-1');
    await facade.unfollow('user-2');

    expect(facade.following()?.items).toEqual([]);
    expect(facade.following()?.totalCount).toBe(0);
  });

  it('appends following pages without duplicating users', async () => {
    repository.getFollowing
      .mockResolvedValueOnce({
        items: [followUser('user-2', { followedByMe: true })],
        page: 1,
        pageSize: 20,
        totalCount: 2,
        totalPages: 2,
      })
      .mockResolvedValueOnce({
        items: [followUser('user-2', { followedByMe: true }), followUser('user-3')],
        page: 2,
        pageSize: 20,
        totalCount: 2,
        totalPages: 2,
      });

    await facade.loadFollowing('user-1');
    await facade.loadMoreFollowing('user-1');

    expect(facade.following()?.items.map((item) => item.userId)).toEqual(['user-2', 'user-3']);
  });

  it('exposes a profile error message when loading fails', async () => {
    repository.getProfile.mockRejectedValue(new Error('boom'));

    await expect(facade.loadProfile()).rejects.toThrow('boom');

    expect(facade.profileError()).not.toBeNull();
    expect(facade.profileLoading()).toBe(false);
  });
});

class FakeUserRepository extends UserRepository {
  getProfile = vi.fn<UserRepository['getProfile']>();
  updateProfile = vi.fn<UserRepository['updateProfile']>();
  uploadAvatar = vi.fn<UserRepository['uploadAvatar']>();
  deleteAvatar = vi.fn<UserRepository['deleteAvatar']>();
  changePassword = vi.fn<UserRepository['changePassword']>();
  getSessions = vi.fn<UserRepository['getSessions']>();
  revokeSession = vi.fn<UserRepository['revokeSession']>();
  follow = vi.fn<UserRepository['follow']>();
  unfollow = vi.fn<UserRepository['unfollow']>();
  getFollowStatus = vi.fn<UserRepository['getFollowStatus']>();
  getFollowers = vi.fn<UserRepository['getFollowers']>();
  getFollowing = vi.fn<UserRepository['getFollowing']>();
}
