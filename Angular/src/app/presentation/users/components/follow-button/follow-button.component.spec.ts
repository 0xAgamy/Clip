import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { UsersFacade } from '@application/users/users.facade';
import { AuthUser } from '@domain/auth/auth-user';
import { ToastService } from '@shared/ui/toast/toast.service';
import { FollowButtonComponent } from './follow-button.component';

function authUser(id: string): AuthUser {
  return {
    id,
    displayName: 'Ada',
    email: 'ada@example.com',
    roles: ['USER'],
    profileImageUrl: null,
  };
}

describe('FollowButtonComponent', () => {
  let fixture: ComponentFixture<FollowButtonComponent>;
  let follow: ReturnType<typeof vi.fn<UsersFacade['follow']>>;
  let unfollow: ReturnType<typeof vi.fn<UsersFacade['unfollow']>>;
  let navigate: ReturnType<typeof vi.fn<Router['navigate']>>;
  let showToast: ReturnType<typeof vi.fn<ToastService['show']>>;

  async function setup(signedInAs: string | null): Promise<void> {
    follow = vi
      .fn<UsersFacade['follow']>()
      .mockResolvedValue({ following: true, followerCount: 8, followingCount: 1 });
    unfollow = vi
      .fn<UsersFacade['unfollow']>()
      .mockResolvedValue({ following: false, followerCount: 6, followingCount: 0 });
    navigate = vi.fn<Router['navigate']>().mockResolvedValue(true);
    showToast = vi.fn<ToastService['show']>();

    const auth = {
      user: signal<AuthUser | null>(signedInAs === null ? null : authUser(signedInAs)),
      isAuthenticated: signal(signedInAs !== null),
    };
    const users = { follow, unfollow };
    const router = { url: '/videos/abc', navigate };

    await TestBed.configureTestingModule({
      imports: [FollowButtonComponent],
      providers: [
        { provide: AuthFacade, useValue: auth },
        { provide: UsersFacade, useValue: users },
        { provide: Router, useValue: router },
        { provide: ToastService, useValue: { show: showToast } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(FollowButtonComponent);
    fixture.componentRef.setInput('userId', 'user-2');
    fixture.componentRef.setInput('displayName', 'Grace');
    fixture.componentRef.setInput('followedByMe', false);
    fixture.componentRef.setInput('followerCount', 7);
    fixture.detectChanges();
  }

  function button(): HTMLButtonElement | null {
    return (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button');
  }

  it('renders nothing for the signed-in user themself', async () => {
    await setup('user-2');

    expect(button()).toBeNull();
  });

  it('shows the follower count and follows on click', async () => {
    await setup('user-1');
    const changed = vi.fn();
    fixture.componentInstance.changed.subscribe(changed);

    expect(button()?.textContent).toContain('Follow');
    expect(button()?.textContent).toContain('7 followers');

    button()?.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(follow).toHaveBeenCalledWith('user-2');
    expect(button()?.textContent).toContain('Following');
    expect(button()?.textContent).toContain('8 followers');
    expect(changed).toHaveBeenCalledWith({
      following: true,
      followerCount: 8,
      followingCount: 1,
    });
  });

  it('rolls back and toasts when the follow call fails', async () => {
    await setup('user-1');
    follow.mockRejectedValue(new Error('boom'));

    button()?.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(button()?.textContent).toContain('Follow');
    expect(button()?.textContent).not.toContain('Following');
    expect(showToast).toHaveBeenCalledWith(expect.any(String), 'error');
  });

  it('redirects guests to login with the current return url', async () => {
    await setup(null);

    button()?.click();
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/auth/login'], {
      queryParams: { returnUrl: '/videos/abc' },
    });
    expect(follow).not.toHaveBeenCalled();
  });
});
