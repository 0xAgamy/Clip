import { inject, Injectable } from '@angular/core';
import { UserRepository } from '@application/users/ports/user.repository';
import { ChangePasswordInput, UpdateProfileInput, UserProfile } from '@domain/users/user-profile';
import { UserSession } from '@domain/users/user-session';
import { ApiClient } from '@infrastructure/http/api-client';
import {
  ChangePasswordRequestContract,
  CurrentUserProfileContract,
  UpdateProfileRequestContract,
  UserSessionContract,
} from './contracts/user.contracts';
import { toUserProfile, toUserSession } from './user.mapper';

@Injectable({ providedIn: 'root' })
export class HttpUserRepository implements UserRepository {
  private readonly api = inject(ApiClient);

  async getProfile(): Promise<UserProfile> {
    return toUserProfile(await this.api.get<CurrentUserProfileContract>('/api/users/me'));
  }

  async updateProfile(input: UpdateProfileInput): Promise<UserProfile> {
    const contract: UpdateProfileRequestContract = {
      displayName: input.displayName,
      bio: input.bio,
    };

    return toUserProfile(await this.api.put<CurrentUserProfileContract>('/api/users/me', contract));
  }

  async uploadAvatar(file: File): Promise<UserProfile> {
    const form = new FormData();
    form.append('avatar', file, file.name);

    return toUserProfile(
      await this.api.putForm<CurrentUserProfileContract>('/api/users/me/avatar', form),
    );
  }

  async deleteAvatar(): Promise<UserProfile> {
    return toUserProfile(await this.api.delete<CurrentUserProfileContract>('/api/users/me/avatar'));
  }

  async changePassword(input: ChangePasswordInput): Promise<void> {
    const contract: ChangePasswordRequestContract = {
      currentPassword: input.currentPassword,
      newPassword: input.newPassword,
    };

    await this.api.post<null>('/api/users/me/change-password', contract);
  }

  async getSessions(): Promise<readonly UserSession[]> {
    const contracts = await this.api.get<readonly UserSessionContract[]>('/api/users/me/sessions');

    return contracts.map(toUserSession);
  }

  async revokeSession(deviceId: string): Promise<void> {
    await this.api.delete<null>(`/api/users/me/sessions/${encodeURIComponent(deviceId)}`);
  }
}
