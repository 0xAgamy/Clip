import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { NotificationsFacade } from '@application/notifications/notifications.facade';
import { UsersFacade } from '@application/users/users.facade';
import { AuthUser } from '@domain/auth/auth-user';
import { UserProfile } from '@domain/users/user-profile';
import { AppShellComponent } from './app-shell.component';

const signedInUser: AuthUser = {
  id: 'user-1',
  displayName: 'Ada',
  email: 'ada@example.com',
  roles: ['USER'],
  profileImageUrl: 'https://img/ada.png',
};

describe('AppShellComponent', () => {
  let logout: ReturnType<typeof vi.fn<AuthFacade['logout']>>;
  let loadProfile: ReturnType<typeof vi.fn<UsersFacade['loadProfile']>>;

  async function createShell(user: AuthUser | null): Promise<ComponentFixture<AppShellComponent>> {
    logout = vi.fn<AuthFacade['logout']>().mockResolvedValue(undefined);
    const loadedProfile: UserProfile = {
      userId: 'user-1',
      displayName: 'Ada',
      email: 'ada@example.com',
      bio: null,
      profileImageUrl: 'https://img/ada.png',
      createdAt: new Date('2026-01-02T03:04:05Z'),
      roles: ['USER'],
      followerCount: 3,
      followingCount: 2,
    };
    loadProfile = vi.fn<UsersFacade['loadProfile']>().mockResolvedValue(loadedProfile);

    await TestBed.configureTestingModule({
      imports: [AppShellComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthFacade,
          useValue: {
            user: signal<AuthUser | null>(user),
            isAuthenticated: () => user !== null,
            isAdmin: () => false,
            logout,
          },
        },
        {
          provide: UsersFacade,
          useValue: { loadProfile },
        },
        {
          provide: NotificationsFacade,
          useValue: {
            notifications: signal(null),
            unreadCount: signal(0),
            badgeCount: signal(0),
            dismissBadge: vi.fn(),
            notificationsLoading: signal(false),
            notificationsError: signal<string | null>(null),
            lastPush: signal(null),
            loadInitial: vi.fn().mockResolvedValue(undefined),
            connect: vi.fn().mockResolvedValue(undefined),
            disconnect: vi.fn().mockResolvedValue(undefined),
            markRead: vi.fn(),
            markAllRead: vi.fn(),
            loadMore: vi.fn(),
          },
        },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(AppShellComponent);
    fixture.detectChanges();

    return fixture;
  }

  function accountButton(fixture: ComponentFixture<AppShellComponent>): HTMLButtonElement {
    return (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>(
      'button[aria-label="Account menu"]',
    )!;
  }

  it('toggles the account menu and loads the profile once for a signed-in user', () => {
    return createShell(signedInUser).then((fixture) => {
      expect(loadProfile).toHaveBeenCalledTimes(1);

      const button = accountButton(fixture);
      expect(button.getAttribute('aria-expanded')).toBe('false');

      button.click();
      fixture.detectChanges();

      expect(button.getAttribute('aria-expanded')).toBe('true');
      const menuText = (fixture.nativeElement as HTMLElement).textContent ?? '';
      expect(menuText).toContain('Account settings');
      expect(menuText).toContain('Manage clips');
      expect(menuText).toContain('Upload a clip');
      expect(menuText).toContain('ada@example.com');

      button.click();
      fixture.detectChanges();

      expect(button.getAttribute('aria-expanded')).toBe('false');
      expect((fixture.nativeElement as HTMLElement).textContent).not.toContain('Upload a clip');
    });
  });

  it('does not duplicate upload and manage links in the primary nav', async () => {
    const fixture = await createShell(signedInUser);

    const pills = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLAnchorElement>('.nav-pill'),
    ).map((link) => link.textContent?.trim());

    expect(pills).toEqual(['Browse', 'Games', 'About']);

    accountButton(fixture).click();
    fixture.detectChanges();

    const menuText = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(menuText).toContain('Manage clips');
    expect(menuText).toContain('Upload a clip');
  });

  it('signs out from the account menu', async () => {
    const fixture = await createShell(signedInUser);

    accountButton(fixture).click();
    fixture.detectChanges();

    const signOut = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>(
        'button[role="menuitem"]',
      ),
    ).find((button) => button.textContent?.includes('Sign out'));

    signOut?.click();
    await fixture.whenStable();

    expect(logout).toHaveBeenCalledTimes(1);
  });

  it('shows a sign-in link and no account menu for anonymous visitors', async () => {
    const fixture = await createShell(null);

    expect(loadProfile).not.toHaveBeenCalled();
    expect(
      (fixture.nativeElement as HTMLElement).querySelector('button[aria-haspopup="menu"]'),
    ).toBeNull();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Sign in');
  });
});
