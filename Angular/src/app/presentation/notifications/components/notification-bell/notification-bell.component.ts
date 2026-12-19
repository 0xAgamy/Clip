import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  HostListener,
  inject,
  signal,
} from '@angular/core';
import { Router } from '@angular/router';
import { NotificationsFacade } from '@application/notifications/notifications.facade';
import { UserNotification } from '@domain/users/user-notification';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { formatRelativeDate } from '../../../videos/video-format';

@Component({
  selector: 'app-notification-bell',
  standalone: true,
  imports: [FormAlertComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './notification-bell.component.html',
})
export class NotificationBellComponent {
  private readonly notifications = inject(NotificationsFacade);
  private readonly router = inject(Router);
  private readonly hostElement = inject(ElementRef<HTMLElement>);

  protected readonly list = this.notifications.notifications;
  protected readonly unreadCount = this.notifications.unreadCount;
  protected readonly badgeCount = this.notifications.badgeCount;
  protected readonly loading = this.notifications.notificationsLoading;
  protected readonly error = this.notifications.notificationsError;

  protected readonly open = signal(false);
  protected readonly failedAvatarIds = signal<ReadonlySet<string>>(new Set());

  protected async toggle(): Promise<void> {
    const opening = !this.open();
    this.open.set(opening);

    if (opening) {
      try {
        await this.notifications.loadInitial();
      } catch {
        // The panel renders the facade error with a retry action.
      }

      // Opening the panel means the user has seen the list: clear the
      // badge to zero. This is display-only — notifications themselves
      // stay unread until clicked or explicitly marked all read.
      this.notifications.dismissBadge();
    } else {
      // Closing without clicking an item also counts as seen (covers any
      // push that arrived while the panel was open).
      this.notifications.dismissBadge();
    }
  }

  protected close(): void {
    this.open.set(false);
  }

  protected async openNotification(entry: UserNotification): Promise<void> {
    this.close();

    if (!entry.isRead) {
      await this.notifications.markRead(entry.id).catch(() => undefined);
    }

    if (entry.videoPublicId !== null) {
      await this.router.navigate(['/videos', entry.videoPublicId]);
    }
  }

  protected async markAllRead(): Promise<void> {
    await this.notifications.markAllRead().catch(() => undefined);
  }

  protected async retry(): Promise<void> {
    await this.notifications.loadInitial().catch(() => undefined);
  }

  protected async loadMore(): Promise<void> {
    await this.notifications.loadMore().catch(() => undefined);
  }

  protected hasMore(): boolean {
    const list = this.list();

    return list !== null && list.items.length < list.totalCount;
  }

  protected markAvatarFailed(key: string): void {
    this.failedAvatarIds.update((current) => new Set([...current, key]));
  }

  protected hasAvatar(entry: UserNotification): boolean {
    return (
      entry.profileImageUrl !== null &&
      !this.failedAvatarIds().has(entry.actorUserId ?? entry.id.toString())
    );
  }

  protected avatarKey(entry: UserNotification): string {
    return entry.actorUserId ?? entry.id.toString();
  }

  protected relativeDate(entry: UserNotification): string {
    return formatRelativeDate(entry.createdAt);
  }

  protected badgeLabel(): string {
    const count = this.badgeCount();

    return count > 99 ? '99+' : `${count}`;
  }

  @HostListener('document:click', ['$event'])
  protected onDocumentClick(event: Event): void {
    if (!this.open()) {
      return;
    }

    const target = event.target as HTMLElement | null;

    if (!this.hostElement.nativeElement.contains(target)) {
      this.close();
    }
  }

  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    this.close();
  }
}
