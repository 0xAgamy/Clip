import { inject, Injectable, signal } from '@angular/core';
import { toUserMessage } from '@application/common/to-user-message';
import { PagedResult } from '@domain/common/paged-result';
import { UserNotification } from '@domain/users/user-notification';
import { NotificationHub } from './ports/notification-hub';
import { NotificationRepository } from './ports/notification.repository';

const NOTIFICATIONS_PAGE_SIZE = 20;

@Injectable({ providedIn: 'root' })
export class NotificationsFacade {
  private readonly repository = inject(NotificationRepository);
  private readonly hub = inject(NotificationHub);

  private readonly notificationsState = signal<PagedResult<UserNotification> | null>(null);
  private readonly unreadCountState = signal(0);
  private readonly badgeCountState = signal(0);
  private readonly loadingState = signal(false);
  private readonly errorState = signal<string | null>(null);
  private readonly lastPushState = signal<UserNotification | null>(null);

  /** Guards against slow responses overwriting newer state. */
  private sequence = 0;

  readonly notifications = this.notificationsState.asReadonly();
  readonly unreadCount = this.unreadCountState.asReadonly();
  readonly badgeCount = this.badgeCountState.asReadonly();
  readonly notificationsLoading = this.loadingState.asReadonly();
  readonly notificationsError = this.errorState.asReadonly();
  readonly lastPush = this.lastPushState.asReadonly();

  async loadInitial(): Promise<void> {
    await this.fetch(1, false);

    try {
      const count = await this.repository.getUnreadCount();
      this.unreadCountState.set(count);
      this.badgeCountState.set(count);
    } catch {
      // The badge stays at its last known value; the list already loaded.
    }
  }

  async loadMore(): Promise<void> {
    const current = this.notificationsState();

    if (current === null || current.items.length >= current.totalCount) {
      return;
    }

    await this.fetch(current.page + 1, true);
  }

  async markRead(id: number): Promise<void> {
    const wasUnread =
      this.notificationsState()?.items.find((item) => item.id === id)?.isRead === false;
    const result = await this.repository.markRead(id);

    const current = this.notificationsState();
    if (current !== null) {
      this.notificationsState.set({
        ...current,
        items: current.items.map((item) => (item.id === id ? result : item)),
      });
    }

    if (wasUnread) {
      this.unreadCountState.update((count) => Math.max(0, count - 1));
      this.badgeCountState.update((count) => Math.max(0, count - 1));
    }
  }

  async markAllRead(): Promise<void> {
    await this.repository.markAllRead();

    const current = this.notificationsState();
    if (current !== null) {
      this.notificationsState.set({
        ...current,
        items: current.items.map((item) => ({ ...item, isRead: true })),
      });
    }

    this.unreadCountState.set(0);
    this.badgeCountState.set(0);
  }

  /** Clears only the navbar badge; notifications keep their read state. */
  dismissBadge(): void {
    this.badgeCountState.set(0);
  }

  async connect(): Promise<void> {
    await this.hub.start((notification) => this.applyPush(notification));
  }

  async disconnect(): Promise<void> {
    await this.hub.stop();
    this.notificationsState.set(null);
    this.unreadCountState.set(0);
    this.badgeCountState.set(0);
    this.lastPushState.set(null);
    this.sequence++;
  }

  applyPush(notification: UserNotification): void {
    this.lastPushState.set(notification);

    const current = this.notificationsState();
    if (current === null) {
      if (!notification.isRead) {
        this.unreadCountState.update((count) => count + 1);
        this.badgeCountState.update((count) => count + 1);
      }
      return;
    }

    const exists = current.items.some((item) => item.id === notification.id);

    this.notificationsState.set({
      ...current,
      items: exists
        ? current.items.map((item) => (item.id === notification.id ? notification : item))
        : [notification, ...current.items],
      totalCount: exists ? current.totalCount : current.totalCount + 1,
    });

    if (!exists && !notification.isRead) {
      this.unreadCountState.update((count) => count + 1);
      this.badgeCountState.update((count) => count + 1);
    }
  }

  private async fetch(page: number, append: boolean): Promise<void> {
    const sequence = ++this.sequence;
    this.loadingState.set(true);
    this.errorState.set(null);

    try {
      const result = await this.repository.getMine(page, NOTIFICATIONS_PAGE_SIZE);

      if (sequence !== this.sequence) {
        return;
      }

      if (!append) {
        this.notificationsState.set(result);
        return;
      }

      const current = this.notificationsState();
      const knownIds = new Set((current?.items ?? []).map((item) => item.id));

      this.notificationsState.set({
        ...result,
        items: [
          ...(current?.items ?? []),
          ...result.items.filter((item) => !knownIds.has(item.id)),
        ],
      });
    } catch (error) {
      if (sequence === this.sequence) {
        this.errorState.set(toUserMessage(error, 'Unable to load your notifications.'));
      }

      throw error;
    } finally {
      if (sequence === this.sequence) {
        this.loadingState.set(false);
      }
    }
  }
}
