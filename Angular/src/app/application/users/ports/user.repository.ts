import { PagedResult } from '@domain/common/paged-result';
import { FollowResult, FollowStatus, FollowUser } from '@domain/users/user-follow';
import { ChangePasswordInput, UpdateProfileInput, UserProfile } from '@domain/users/user-profile';
import { UserSession } from '@domain/users/user-session';

export abstract class UserRepository {
  abstract getProfile(): Promise<UserProfile>;

  abstract updateProfile(input: UpdateProfileInput): Promise<UserProfile>;

  abstract uploadAvatar(file: File): Promise<UserProfile>;

  abstract deleteAvatar(): Promise<UserProfile>;

  abstract changePassword(input: ChangePasswordInput): Promise<void>;

  abstract getSessions(): Promise<readonly UserSession[]>;

  abstract revokeSession(deviceId: string): Promise<void>;

  abstract follow(userId: string): Promise<FollowResult>;

  abstract unfollow(userId: string): Promise<FollowResult>;

  abstract getFollowStatus(userId: string): Promise<FollowStatus>;

  abstract getFollowers(
    userId: string,
    page: number,
    pageSize: number,
  ): Promise<PagedResult<FollowUser>>;

  abstract getFollowing(
    userId: string,
    page: number,
    pageSize: number,
  ): Promise<PagedResult<FollowUser>>;
}
