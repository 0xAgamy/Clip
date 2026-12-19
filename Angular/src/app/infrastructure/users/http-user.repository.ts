import { inject, Injectable } from '@angular/core';
import { UserRepository } from '@application/users/ports/user.repository';
import { PagedResult } from '@domain/common/paged-result';
import { FollowResult, FollowStatus, FollowUser } from '@domain/users/user-follow';
import { ChangePasswordInput, UpdateProfileInput, UserProfile } from '@domain/users/user-profile';
import { UserSession } from '@domain/users/user-session';
import { ApiClient } from '@infrastructure/http/api-client';
import { PagedResultContract } from '@infrastructure/http/paged-result.contract';
import {
  ChangePasswordRequestContract,
  CurrentUserProfileContract,
  FollowResultContract,
  FollowStatusContract,
  FollowUserContract,
  UpdateProfileRequestContract,
  UserSessionContract,
} from './contracts/user.contracts';
import { toFollowResult, toFollowStatus, toFollowUser, toUserProfile, toUserSession } from './user.mapper';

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

  async follow(userId: string): Promise<FollowResult> {
    return toFollowResult(
      await this.api.post<FollowResultContract>(
        `/api/users/${encodeURIComponent(userId)}/follow`,
        null,
      ),
    );
  }

  async unfollow(userId: string): Promise<FollowResult> {
    return toFollowResult(
      await this.api.delete<FollowResultContract>(
        `/api/users/${encodeURIComponent(userId)}/follow`,
      ),
    );
  }

  async getFollowStatus(userId: string): Promise<FollowStatus> {
    return toFollowStatus(
      await this.api.get<FollowStatusContract>(
        `/api/users/${encodeURIComponent(userId)}/follow`,
      ),
    );
  }

  async getFollowers(
    userId: string,
    page: number,
    pageSize: number,
  ): Promise<PagedResult<FollowUser>> {
    const contract = await this.api.get<PagedResultContract<FollowUserContract>>(
      `/api/users/${encodeURIComponent(userId)}/followers`,
      { page, pageSize },
    );

    return toFollowUserPage(contract);
  }

  async getFollowing(
    userId: string,
    page: number,
    pageSize: number,
  ): Promise<PagedResult<FollowUser>> {
    const contract = await this.api.get<PagedResultContract<FollowUserContract>>(
      `/api/users/${encodeURIComponent(userId)}/following`,
      { page, pageSize },
    );

    return toFollowUserPage(contract);
  }
}

function toFollowUserPage(
  contract: PagedResultContract<FollowUserContract>,
): PagedResult<FollowUser> {
  return {
    items: contract.items.map(toFollowUser),
    page: contract.page,
    pageSize: contract.pageSize,
    totalCount: contract.totalCount,
    totalPages: contract.totalPages,
  };
}
