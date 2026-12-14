export interface CurrentUserProfileContract {
  readonly userId: string;
  readonly displayName: string;
  readonly email: string;
  readonly bio: string | null;
  readonly profileImageUrl: string | null;
  readonly createdAt: string;
  readonly roles: readonly string[];
}

export interface UpdateProfileRequestContract {
  readonly displayName: string;
  readonly bio: string | null;
}

export interface ChangePasswordRequestContract {
  readonly currentPassword: string;
  readonly newPassword: string;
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
