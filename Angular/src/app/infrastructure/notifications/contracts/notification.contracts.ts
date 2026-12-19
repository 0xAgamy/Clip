export interface NotificationContract {
  readonly id: number;
  readonly type: string;
  readonly message: string | null;
  readonly actorUserId: string | null;
  readonly actorDisplayName: string | null;
  readonly profileImageUrl: string | null;
  readonly videoPublicId: string | null;
  readonly videoTitle: string | null;
  readonly isRead: boolean;
  readonly createdAt: string;
}

export interface UnreadCountContract {
  readonly count: number;
}
