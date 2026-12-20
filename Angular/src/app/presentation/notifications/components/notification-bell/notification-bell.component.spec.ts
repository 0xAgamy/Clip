import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { NotificationsFacade } from '@application/notifications/notifications.facade';
import { PagedResult } from '@domain/common/paged-result';
import { UserNotification } from '@domain/users/user-notification';
import { NotificationBellComponent } from './notification-bell.component';

function notification(overrides: Partial<UserNotification> = {}): UserNotification {
  return {
    id: 1,
    type: 'NewVideo',
    message: 'Grace uploaded a new video: Speedrun',
    actorUserId: 'user-2',
    actorDisplayName: 'Grace',
    profileImageUrl: null,
    videoPublicId: 'video-1',
    videoTitle: 'Speedrun',
    isRead: false,
    createdAt: new Date('2026-01-02T03:04:05Z'),
    ...overrides,
  };
}

describe('NotificationBellComponent', () => {
  let fixture: ComponentFixture<NotificationBellComponent>;
  let loadInitial: ReturnType<typeof vi.fn<NotificationsFacade['loadInitial']>>;
  let markRead: ReturnType<typeof vi.fn<NotificationsFacade['markRead']>>;
  let markAllRead: ReturnType<typeof vi.fn<NotificationsFacade['markAllRead']>>;
  let navigate: ReturnType<typeof vi.fn<Router['navigate']>>;
  let dismissBadge: ReturnType<typeof vi.fn<NotificationsFacade['dismissBadge']>>;
  let badgeCount: ReturnType<typeof signal<number>>;

  async function setup(unread: number): Promise<void> {
    loadInitial = vi.fn<NotificationsFacade['loadInitial']>().mockResolvedValue(undefined);
    markRead = vi.fn<NotificationsFacade['markRead']>().mockResolvedValue(undefined);
    markAllRead = vi.fn<NotificationsFacade['markAllRead']>().mockResolvedValue(undefined);
    navigate = vi.fn<Router['navigate']>().mockResolvedValue(true);
    dismissBadge = vi.fn<NotificationsFacade['dismissBadge']>();
    badgeCount = signal(unread);

    const page: PagedResult<UserNotification> = {
      items: [notification()],
      page: 1,
      pageSize: 20,
      totalCount: 1,
      totalPages: 1,
    };

    await TestBed.configureTestingModule({
      imports: [NotificationBellComponent],
      providers: [
        {
          provide: NotificationsFacade,
          useValue: {
            notifications: signal(page),
            unreadCount: signal(unread),
            badgeCount,
            dismissBadge,
            notificationsLoading: signal(false),
            notificationsError: signal<string | null>(null),
            lastPush: signal<UserNotification | null>(null),
            loadInitial,
            loadMore: vi.fn(),
            markRead,
            markAllRead,
            connect: vi.fn(),
            disconnect: vi.fn(),
          },
        },
        { provide: Router, useValue: { navigate } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(NotificationBellComponent);
    fixture.detectChanges();
  }

  function bellButton(): HTMLButtonElement {
    return (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>(
      'button[aria-haspopup="dialog"]',
    )!;
  }

  it('hides the badge at zero and shows the count above zero', async () => {
    await setup(0);
    expect(bellButton().textContent).not.toContain('0');

    badgeCount.set(3);
    fixture.detectChanges();

    expect(bellButton().textContent).toContain('3');
  });

  it('opens the panel on click and loads notifications', async () => {
    await setup(1);

    bellButton().click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(loadInitial).toHaveBeenCalledTimes(1);
    expect(dismissBadge).toHaveBeenCalledTimes(1);
    expect(markAllRead).not.toHaveBeenCalled();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain(
      'Grace uploaded a new video: Speedrun',
    );
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Mark all read');

    // Closing the panel without clicking any notification also clears the
    // badge (but still does not mark anything read).
    bellButton().click();
    await fixture.whenStable();

    expect(dismissBadge).toHaveBeenCalledTimes(2);
    expect(markAllRead).not.toHaveBeenCalled();
  });

  it('marks a clicked notification read and navigates to its video', async () => {
    await setup(1);
    bellButton().click();
    await fixture.whenStable();
    fixture.detectChanges();

    const row = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('button'),
    ).find((button) => button.textContent?.includes('Grace uploaded'));

    row?.click();
    await fixture.whenStable();

    expect(markRead).toHaveBeenCalledWith(1);
    expect(navigate).toHaveBeenCalledWith(['/videos', 'video-1']);
  });
});
