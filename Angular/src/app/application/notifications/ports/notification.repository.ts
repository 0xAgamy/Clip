import { PagedResult } from '@domain/common/paged-result';
import { UserNotification } from '@domain/users/user-notification';

export abstract class NotificationRepository {
  abstract getMine(page: number, pageSize: number): Promise<PagedResult<UserNotification>>;

  abstract getUnreadCount(): Promise<number>;

  abstract markRead(id: number): Promise<UserNotification>;

  abstract markAllRead(): Promise<void>;
}
