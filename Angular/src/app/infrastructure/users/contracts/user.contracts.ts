export interface CurrentUserProfileContract {
  readonly userId: string;
  readonly displayName: string;
  readonly email: string;
  readonly bio: string | null;
  readonly profileImageUrl: string | null;
  readonly createdAt: string;
  readonly roles: readonly string[];
  readonly followerCount: number;
  readonly followingCount: number;
}

export interface UpdateProfileRequestContract {
  readonly displayName: string;
  readonly bio: string | null;
}

export interface ChangePasswordRequestContract {
  readonly currentPassword: string;
  readonly newPassword: string;
}

export interface FollowResultContract {
  readonly following: boolean;
  readonly followerCount: number;
  readonly followingCount: number;
}

export interface FollowStatusContract {
  readonly following: boolean;
  readonly followerCount: number;
  readonly followingCount: number;
}

export interface FollowUserContract {
  readonly userId: string;
  readonly displayName: string;
  readonly bio: string | null;
  readonly profileImageUrl: string | null;
  readonly followedAt: string;
  readonly followedByMe: boolean;
}

export interface UserSessionContract {
  readonly deviceId: string;
  readonly deviceName: string | null;
  readonly deviceType: string | null;
  readonly createdAtUtc: string;
  readonly lastUsedAtUtc: string;
  readonly expiresAtUtc: string;
  readonly isCurrent: boolean;
}
