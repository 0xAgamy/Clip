import { inject, Injectable } from '@angular/core';
import { NotificationRepository } from '@application/notifications/ports/notification.repository';
import { PagedResult } from '@domain/common/paged-result';
import { UserNotification } from '@domain/users/user-notification';
import { ApiClient } from '@infrastructure/http/api-client';
import { PagedResultContract } from '@infrastructure/http/paged-result.contract';
import {
  NotificationContract,
  UnreadCountContract,
} from './contracts/notification.contracts';
import { toNotification } from './notification.mapper';

@Injectable({ providedIn: 'root' })
export class HttpNotificationRepository implements NotificationRepository {
  private readonly api = inject(ApiClient);

  async getMine(page: number, pageSize: number): Promise<PagedResult<UserNotification>> {
    const contract = await this.api.get<PagedResultContract<NotificationContract>>(
      '/api/users/me/notifications',
      { page, pageSize },
    );

    return {
      items: contract.items.map(toNotification),
      page: contract.page,
      pageSize: contract.pageSize,
      totalCount: contract.totalCount,
      totalPages: contract.totalPages,
    };
  }

  async getUnreadCount(): Promise<number> {
    const contract = await this.api.get<UnreadCountContract>(
      '/api/users/me/notifications/unread-count',
    );

    return contract.count;
  }

  async markRead(id: number): Promise<UserNotification> {
    return toNotification(
      await this.api.post<NotificationContract>(
        `/api/users/me/notifications/${id}/read`,
        null,
      ),
    );
  }

  async markAllRead(): Promise<void> {
    await this.api.post<null>('/api/users/me/notifications/read-all', null);
  }
}
