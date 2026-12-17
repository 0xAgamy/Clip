import { TestBed } from '@angular/core/testing';
import { ApiError } from '@application/common/api-error';
import { AuthSession, AuthTokens } from '@domain/auth/auth-session';
import { AuthUser } from '@domain/auth/auth-user';
import { AuthFacade } from './auth.facade';
import { AuthSessionStore } from './auth-session.store';
import { AccessTokenParser } from './ports/access-token.parser';
import { AuthRepository } from './ports/auth.repository';
import { AuthTokenStorage } from './ports/auth-token-storage';
import { DeviceIdentity } from './ports/device-identity';

const user: AuthUser = {
  id: 'user-1',
  displayName: 'Ada',
  email: 'ada@example.com',
  roles: ['ADMIN'],
  profileImageUrl: null,
};

const tokens: AuthTokens = {
  accessToken: 'access-1',
  accessTokenExpiresAtUtc: new Date('2026-12-02T12:00:00Z'),
  refreshToken: 'refresh-1',
  refreshTokenExpiresAtUtc: new Date('2027-01-02T12:00:00Z'),
};

describe('AuthFacade', () => {
  let facade: AuthFacade;
  let repository: FakeAuthRepository;
  let storage: MemoryTokenStorage;
  let parser: FakeAccessTokenParser;

  beforeEach(() => {
    repository = new FakeAuthRepository();
    storage = new MemoryTokenStorage();
    parser = new FakeAccessTokenParser();

    TestBed.configureTestingModule({
      providers: [
        { provide: AuthRepository, useValue: repository },
        { provide: AuthTokenStorage, useValue: storage },
        { provide: AccessTokenParser, useValue: parser },
        {
          provide: DeviceIdentity,
          useValue: {
            get: () => ({ id: 'device-1', name: 'Chrome on Linux', type: 'desktop' }),
          },
        },
      ],
    });

    facade = TestBed.inject(AuthFacade);
  });

  it('stores the session and persists the rotated refresh token on login', async () => {
    repository.login.mockResolvedValue({ tokens, user });

    const result = await facade.login({ email: ' ada@example.com ', password: 'secret' });

    expect(result).toEqual(user);
    expect(repository.login).toHaveBeenCalledWith({
      email: 'ada@example.com',
      password: 'secret',
      deviceId: 'device-1',
      deviceName: 'Chrome on Linux',
      deviceType: 'desktop',
    });
    expect(storage.read()).toBe('refresh-1');
    expect(TestBed.inject(AuthSessionStore).isAuthenticated()).toBe(true);
    expect(facade.isAdmin()).toBe(true);
  });

  it('shares one refresh call across concurrent requests', async () => {
    storage.write('stored-refresh');
    let resolveRefresh!: (value: AuthTokens) => void;
    repository.refreshImpl = () =>
      new Promise<AuthTokens>((resolve) => {
        resolveRefresh = resolve;
      });

    const first = facade.refreshSession();
    const second = facade.refreshSession();

    expect(repository.refresh).toHaveBeenCalledTimes(1);

    resolveRefresh({ ...tokens, accessToken: 'access-2', refreshToken: 'refresh-2' });

    await expect(first).resolves.toBe(true);
    await expect(second).resolves.toBe(true);
    expect(parser.parse).toHaveBeenCalledWith('access-2');
    expect(storage.read()).toBe('refresh-2');
    expect(facade.isAuthenticated()).toBe(true);
  });

  it('clears the session when refresh is rejected', async () => {
    storage.write('stale-refresh');
    repository.refreshImpl = () =>
      Promise.reject(new ApiError(401, 'Refresh token expired'));

    await expect(facade.refreshSession()).resolves.toBe(false);

    expect(storage.read()).toBeNull();
    expect(facade.isAuthenticated()).toBe(false);
  });

  it('keeps the refresh token when refresh fails transiently', async () => {
    storage.write('stored-refresh');
    repository.refreshImpl = () =>
      Promise.reject(new ApiError(0, 'Unable to reach the server'));

    await expect(facade.refreshSession()).resolves.toBe(false);

    expect(storage.read()).toBe('stored-refresh');
  });

  it('patches the session user when a profile update is applied', async () => {
    repository.login.mockResolvedValue({ tokens, user });

    await facade.login({ email: 'ada@example.com', password: 'secret' });
    facade.applyProfileUpdate({
      userId: 'user-1',
      displayName: 'Grace Hopper',
      email: 'ada@example.com',
      bio: 'Compilers',
      profileImageUrl: 'https://img/avatar.png',
      createdAt: new Date('2026-01-02T03:04:05Z'),
      roles: ['ADMIN'],
      followerCount: 0,
      followingCount: 0,
    });

    expect(facade.user()).toEqual({
      ...user,
      displayName: 'Grace Hopper',
      profileImageUrl: 'https://img/avatar.png',
    });
  });

  it('preserves the profile image URL across a token refresh', async () => {
    const userWithAvatar: AuthUser = {
      ...user,
      profileImageUrl: 'https://img/avatar.png',
    };
    repository.login.mockResolvedValue({ tokens, user: userWithAvatar });
    repository.refreshImpl = () =>
      Promise.resolve({ ...tokens, accessToken: 'access-2', refreshToken: 'refresh-2' });

    await facade.login({ email: 'ada@example.com', password: 'secret' });
    await facade.refreshSession();

    expect(facade.user()?.profileImageUrl).toBe('https://img/avatar.png');
    expect(facade.user()?.displayName).toBe(user.displayName);
  });

  it('clears the local session on logout-all', async () => {
    repository.login.mockResolvedValue({ tokens, user });
    repository.logoutAll.mockResolvedValue(undefined);

    await facade.login({ email: 'ada@example.com', password: 'secret' });
    await facade.logoutAll();

    expect(repository.logoutAll).toHaveBeenCalledTimes(1);
    expect(facade.isAuthenticated()).toBe(false);
    expect(storage.read()).toBeNull();
  });
});

class FakeAuthRepository extends AuthRepository {
  login = vi.fn<(input: Parameters<AuthRepository['login']>[0]) => Promise<AuthSession>>();
  register = vi.fn<AuthRepository['register']>();
  verifyEmail = vi.fn<AuthRepository['verifyEmail']>();
  resendOtp = vi.fn<AuthRepository['resendOtp']>();
  logout = vi.fn<AuthRepository['logout']>();
  forgotPassword = vi.fn<AuthRepository['forgotPassword']>();
  resetPassword = vi.fn<AuthRepository['resetPassword']>();
  deleteAccount = vi.fn<AuthRepository['deleteAccount']>();
  logoutAll = vi.fn<AuthRepository['logoutAll']>();
  refreshImpl: () => Promise<AuthTokens> = () => Promise.resolve(tokens);
  refresh = vi.fn<AuthRepository['refresh']>(() => this.refreshImpl());
}

class MemoryTokenStorage extends AuthTokenStorage {
  private refreshToken: string | null = null;

  read(): string | null {
    return this.refreshToken;
  }

  write(refreshToken: string): void {
    this.refreshToken = refreshToken;
  }

  clear(): void {
    this.refreshToken = null;
  }
}

class FakeAccessTokenParser extends AccessTokenParser {
  parse = vi.fn<AccessTokenParser['parse']>(() => user);
}
