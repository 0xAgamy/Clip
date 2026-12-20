export const NotificationTypes = {
  NewVideo: 'NewVideo',
} as const;

export type NotificationType =
  (typeof NotificationTypes)[keyof typeof NotificationTypes];

export interface UserNotification {
  readonly id: number;
  readonly type: NotificationType | string;
  readonly message: string | null;
  readonly actorUserId: string | null;
  readonly actorDisplayName: string | null;
  readonly profileImageUrl: string | null;
  readonly videoPublicId: string | null;
  readonly videoTitle: string | null;
  readonly isRead: boolean;
  readonly createdAt: Date;
}
