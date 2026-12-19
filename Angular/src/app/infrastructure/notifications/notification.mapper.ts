import { UserNotification } from '@domain/users/user-notification';
import { NotificationContract } from './contracts/notification.contracts';

export function toNotification(contract: NotificationContract): UserNotification {
  return {
    id: contract.id,
    type: contract.type,
    message: contract.message ?? null,
    actorUserId: contract.actorUserId ?? null,
    actorDisplayName: contract.actorDisplayName ?? null,
    profileImageUrl: contract.profileImageUrl ?? null,
    videoPublicId: contract.videoPublicId ?? null,
    videoTitle: contract.videoTitle ?? null,
    isRead: contract.isRead ?? false,
    createdAt: new Date(contract.createdAt),
  };
}
