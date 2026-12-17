export interface FollowResult {
  readonly following: boolean;
  readonly followerCount: number;
  readonly followingCount: number;
}

export interface FollowStatus {
  readonly following: boolean;
  readonly followerCount: number;
  readonly followingCount: number;
}

export interface FollowUser {
  readonly userId: string;
  readonly displayName: string;
  readonly bio: string | null;
  readonly profileImageUrl: string | null;
  readonly followedAt: Date;
  readonly followedByMe: boolean;
}
