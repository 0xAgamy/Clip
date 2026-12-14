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
}
