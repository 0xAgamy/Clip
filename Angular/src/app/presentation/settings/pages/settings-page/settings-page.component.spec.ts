import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { UsersFacade } from '@application/users/users.facade';
import { UserProfile } from '@domain/users/user-profile';
import { SettingsPageComponent } from './settings-page.component';

const loadedProfile: UserProfile = {
  userId: 'user-1',
  displayName: 'Ada Lovelace',
  email: 'ada@example.com',
  bio: 'First programmer',
  profileImageUrl: 'https://img/ada.png',
  createdAt: new Date('2026-01-02T03:04:05Z'),
  roles: ['USER', 'ADMIN'],
  followerCount: 4,
  followingCount: 5,
};

describe('SettingsPageComponent', () => {
  let fixture: ComponentFixture<SettingsPageComponent>;

  beforeEach(async () => {
    const users = {
      profile: signal<UserProfile | null>(loadedProfile),
      profileLoading: signal(false),
      profileError: signal<string | null>(null),
      sessions: signal([]),
      sessionsLoading: signal(false),
      sessionsError: signal<string | null>(null),
      followers: signal(null),
      followersLoading: signal(false),
      followersError: signal<string | null>(null),
      following: signal(null),
      followingLoading: signal(false),
      followingError: signal<string | null>(null),
      loadProfile: vi.fn<UsersFacade['loadProfile']>().mockResolvedValue(loadedProfile),
      loadSessions: vi.fn<UsersFacade['loadSessions']>().mockResolvedValue([]),
      updateProfile: vi.fn<UsersFacade['updateProfile']>(),
      uploadAvatar: vi.fn<UsersFacade['uploadAvatar']>(),
      deleteAvatar: vi.fn<UsersFacade['deleteAvatar']>(),
      changePassword: vi.fn<UsersFacade['changePassword']>(),
      revokeSession: vi.fn<UsersFacade['revokeSession']>(),
      revokeAllSessions: vi.fn<UsersFacade['revokeAllSessions']>(),
      loadFollowers: vi.fn<UsersFacade['loadFollowers']>().mockResolvedValue([]),
      loadFollowing: vi.fn<UsersFacade['loadFollowing']>().mockResolvedValue([]),
      loadMoreFollowers: vi.fn<UsersFacade['loadMoreFollowers']>(),
      loadMoreFollowing: vi.fn<UsersFacade['loadMoreFollowing']>(),
      follow: vi.fn<UsersFacade['follow']>(),
      unfollow: vi.fn<UsersFacade['unfollow']>(),
    };

    const auth = {
      deleteAccount: vi.fn<AuthFacade['deleteAccount']>(),
      user: signal({
        id: 'user-1',
        displayName: 'Ada Lovelace',
        email: 'ada@example.com',
        roles: ['USER'] as const,
        profileImageUrl: null,
      }),
      isAuthenticated: signal(true),
    };

    await TestBed.configureTestingModule({
      imports: [SettingsPageComponent],
      providers: [
        provideRouter([]),
        { provide: UsersFacade, useValue: users },
        { provide: AuthFacade, useValue: auth },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(SettingsPageComponent);
    fixture.detectChanges();
  });

  it('renders the identity banner with name, email, joined date, and role badge', () => {
    const root = fixture.nativeElement as HTMLElement;
    const text = root.textContent ?? '';

    expect(text).toContain('Ada Lovelace');
    expect(text).toContain('ada@example.com');
    expect(text).toContain('Joined');
    expect(text).toContain('4 followers');
    expect(text).toContain('5 following');
    expect(text).toContain('ADMIN');
    expect(text).not.toContain('USER');
  });

  it('renders section navigation buttons for every settings section', () => {
    const root = fixture.nativeElement as HTMLElement;
    const buttons = Array.from(root.querySelectorAll<HTMLButtonElement>('aside button'));
    const labels = buttons.map((button) => button.textContent?.replace(/\s+/g, ' ').trim());

    expect(labels).toEqual([
      'person Profile',
      'lock Security',
      'devices Sessions',
      'group Following',
      'warning Danger zone',
    ]);
    expect(root.querySelector('#settings-danger')).not.toBeNull();
    // No fragment anchors: sidebar clicks must never change the route.
    expect(root.querySelectorAll('aside a[href^="#settings-"]')).toHaveLength(0);
  });

  it('scrolls to the section when a sidebar button is clicked', () => {
    const root = fixture.nativeElement as HTMLElement;
    const scrollIntoView = vi.fn();
    Element.prototype.scrollIntoView = scrollIntoView;

    const securityButton = Array.from(
      root.querySelectorAll<HTMLButtonElement>('aside button'),
    ).find((button) => button.textContent?.includes('Security'));

    securityButton?.click();
    fixture.detectChanges();

    expect(scrollIntoView).toHaveBeenCalledWith({
      behavior: 'smooth',
      block: 'start',
    });
    expect(securityButton?.getAttribute('aria-current')).toBe('true');

    vi.restoreAllMocks();
  });
});
