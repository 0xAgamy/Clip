export interface UserProfile {
  readonly userId: string;
  readonly displayName: string;
  readonly email: string;
  readonly bio: string | null;
  readonly profileImageUrl: string | null;
  readonly createdAt: Date;
  readonly roles: readonly string[];
  readonly followerCount: number;
  readonly followingCount: number;
}

export interface UpdateProfileInput {
  readonly displayName: string;
  readonly bio: string | null;
}

export interface ChangePasswordInput {
  readonly currentPassword: string;
  readonly newPassword: string;
}
