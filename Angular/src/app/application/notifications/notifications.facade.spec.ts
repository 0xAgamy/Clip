import { TestBed } from '@angular/core/testing';
import { PagedResult } from '@domain/common/paged-result';
import { UserNotification } from '@domain/users/user-notification';
import { NotificationHub } from './ports/notification-hub';
import { NotificationRepository } from './ports/notification.repository';
import { NotificationsFacade } from './notifications.facade';

function notification(id: number, overrides: Partial<UserNotification> = {}): UserNotification {
  return {
    id,
    type: 'NewVideo',
    message: `Uploaded ${id}`,
    actorUserId: 'user-2',
    actorDisplayName: 'Grace',
    profileImageUrl: null,
    videoPublicId: `video-${id}`,
    videoTitle: `Clip ${id}`,
    isRead: false,
    createdAt: new Date('2026-01-02T03:04:05Z'),
    ...overrides,
  };
}

function page(
  items: readonly UserNotification[],
  totalCount: number,
  pageNumber = 1,
): PagedResult<UserNotification> {
  return {
    items,
    page: pageNumber,
    pageSize: 20,
    totalCount,
    totalPages: Math.max(1, Math.ceil(totalCount / 20)),
  };
}

describe('NotificationsFacade', () => {
  let facade: NotificationsFacade;
  let repository: FakeNotificationRepository;
  let hub: FakeNotificationHub;

  beforeEach(() => {
    repository = new FakeNotificationRepository();
    hub = new FakeNotificationHub();

    TestBed.configureTestingModule({
      providers: [
        { provide: NotificationRepository, useValue: repository },
        { provide: NotificationHub, useValue: hub },
      ],
    });

    facade = TestBed.inject(NotificationsFacade);
  });

  it('loads the initial list and unread count', async () => {
    repository.getMine.mockResolvedValue(page([notification(2), notification(1)], 2));
    repository.getUnreadCount.mockResolvedValue(2);

    await facade.loadInitial();

    expect(facade.notifications()?.items.map((item) => item.id)).toEqual([2, 1]);
    expect(facade.unreadCount()).toBe(2);
    expect(facade.badgeCount()).toBe(2);
    expect(facade.notificationsLoading()).toBe(false);
  });

  it('prepends a push, bumps the badge, and dedupes by id', async () => {
    repository.getMine.mockResolvedValue(page([notification(1)], 1));
    repository.getUnreadCount.mockResolvedValue(1);
    await facade.loadInitial();

    facade.applyPush(notification(2));
    facade.applyPush(notification(2));

    expect(facade.notifications()?.items.map((item) => item.id)).toEqual([2, 1]);
    expect(facade.notifications()?.totalCount).toBe(2);
    expect(facade.unreadCount()).toBe(2);
    expect(facade.lastPush()?.id).toBe(2);
  });

  it('dismissBadge zeroes only the badge, keeping notifications unread', async () => {
    repository.getMine.mockResolvedValue(page([notification(1)], 1));
    repository.getUnreadCount.mockResolvedValue(1);
    await facade.loadInitial();

    facade.dismissBadge();

    expect(facade.badgeCount()).toBe(0);
    expect(facade.unreadCount()).toBe(1);
    expect(facade.notifications()?.items[0].isRead).toBe(false);
    expect(repository.markAllRead).not.toHaveBeenCalled();
  });

  it('marks one notification read and decrements once', async () => {
    repository.getMine.mockResolvedValue(page([notification(1)], 1));
    repository.getUnreadCount.mockResolvedValue(1);
    repository.markRead.mockResolvedValue(notification(1, { isRead: true }));
    await facade.loadInitial();

    await facade.markRead(1);
    await facade.markRead(1);

    expect(repository.markRead).toHaveBeenCalledTimes(2);
    expect(facade.notifications()?.items[0].isRead).toBe(true);
    expect(facade.unreadCount()).toBe(0);
  });

  it('marks all read and zeroes the badge', async () => {
    repository.getMine.mockResolvedValue(page([notification(1)], 1));
    repository.getUnreadCount.mockResolvedValue(3);
    repository.markAllRead.mockResolvedValue(undefined);
    await facade.loadInitial();

    await facade.markAllRead();

    expect(facade.notifications()?.items[0].isRead).toBe(true);
    expect(facade.unreadCount()).toBe(0);
  });

  it('connects the hub to applyPush and disconnect clears state', async () => {
    repository.getMine.mockResolvedValue(page([notification(1)], 1));
    repository.getUnreadCount.mockResolvedValue(1);
    await facade.loadInitial();

    await facade.connect();
    hub.emit(notification(5));

    expect(facade.notifications()?.items[0].id).toBe(5);

    await facade.disconnect();

    expect(hub.stop).toHaveBeenCalledTimes(1);
    expect(facade.notifications()).toBeNull();
    expect(facade.unreadCount()).toBe(0);
    expect(facade.lastPush()).toBeNull();
  });

  it('appends later pages without duplicating notifications', async () => {
    repository.getMine
      .mockResolvedValueOnce(page([notification(2)], 2, 1))
      .mockResolvedValueOnce(page([notification(2), notification(1)], 2, 2));
    repository.getUnreadCount.mockResolvedValue(0);

    await facade.loadInitial();
    await facade.loadMore();

    expect(facade.notifications()?.items.map((item) => item.id)).toEqual([2, 1]);
  });
});

class FakeNotificationRepository extends NotificationRepository {
  getMine = vi.fn<NotificationRepository['getMine']>();
  getUnreadCount = vi.fn<NotificationRepository['getUnreadCount']>();
  markRead = vi.fn<NotificationRepository['markRead']>();
  markAllRead = vi.fn<NotificationRepository['markAllRead']>();
}

class FakeNotificationHub extends NotificationHub {
  start = vi.fn<NotificationHub['start']>(async (handler) => {
    this.handler = handler;
  });
  stop = vi.fn<NotificationHub['stop']>().mockResolvedValue(undefined);

  private handler: ((notification: UserNotification) => void) | null = null;

  emit(notification: UserNotification): void {
    this.handler?.(notification);
  }
}
