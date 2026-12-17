import { inject, Injectable, signal } from '@angular/core';
import { AuthFacade } from '@application/auth/auth.facade';
import { toUserMessage } from '@application/common/to-user-message';
import { PagedResult } from '@domain/common/paged-result';
import { FollowResult, FollowUser } from '@domain/users/user-follow';
import { ChangePasswordInput, UpdateProfileInput, UserProfile } from '@domain/users/user-profile';
import { UserSession } from '@domain/users/user-session';
import { UserRepository } from './ports/user.repository';

const FOLLOW_PAGE_SIZE = 20;

@Injectable({ providedIn: 'root' })
export class UsersFacade {
  private readonly repository = inject(UserRepository);
  private readonly auth = inject(AuthFacade);

  private readonly profileState = signal<UserProfile | null>(null);
  private readonly profileLoadingState = signal(false);
  private readonly profileErrorState = signal<string | null>(null);
  private readonly sessionsState = signal<readonly UserSession[] | null>(null);
  private readonly sessionsLoadingState = signal(false);
  private readonly sessionsErrorState = signal<string | null>(null);
  private readonly followersState = signal<PagedResult<FollowUser> | null>(null);
  private readonly followersLoadingState = signal(false);
  private readonly followersErrorState = signal<string | null>(null);
  private readonly followingState = signal<PagedResult<FollowUser> | null>(null);
  private readonly followingLoadingState = signal(false);
  private readonly followingErrorState = signal<string | null>(null);

  /** Guards against slow responses overwriting newer state. */
  private profileSequence = 0;
  private sessionsSequence = 0;
  private followersSequence = 0;
  private followingSequence = 0;
  private followingUserId: string | null = null;

  readonly profile = this.profileState.asReadonly();
  readonly profileLoading = this.profileLoadingState.asReadonly();
  readonly profileError = this.profileErrorState.asReadonly();
  readonly sessions = this.sessionsState.asReadonly();
  readonly sessionsLoading = this.sessionsLoadingState.asReadonly();
  readonly sessionsError = this.sessionsErrorState.asReadonly();
  readonly followers = this.followersState.asReadonly();
  readonly followersLoading = this.followersLoadingState.asReadonly();
  readonly followersError = this.followersErrorState.asReadonly();
  readonly following = this.followingState.asReadonly();
  readonly followingLoading = this.followingLoadingState.asReadonly();
  readonly followingError = this.followingErrorState.asReadonly();

  async loadProfile(): Promise<UserProfile> {
    const sequence = ++this.profileSequence;
    this.profileLoadingState.set(true);
    this.profileErrorState.set(null);

    try {
      const profile = await this.repository.getProfile();

      if (sequence !== this.profileSequence) {
        return profile;
      }

      this.profileState.set(profile);
      this.auth.applyProfileUpdate(profile);
      return profile;
    } catch (error) {
      if (sequence === this.profileSequence) {
        this.profileErrorState.set(toUserMessage(error, 'Unable to load your profile.'));
      }

      throw error;
    } finally {
      if (sequence === this.profileSequence) {
        this.profileLoadingState.set(false);
      }
    }
  }

  async updateProfile(input: UpdateProfileInput): Promise<UserProfile> {
    const profile = await this.repository.updateProfile(input);

    this.profileState.set(profile);
    this.auth.applyProfileUpdate(profile);

    return profile;
  }

  async uploadAvatar(file: File): Promise<UserProfile> {
    const profile = await this.repository.uploadAvatar(file);

    this.profileState.set(profile);
    this.auth.applyProfileUpdate(profile);

    return profile;
  }

  async deleteAvatar(): Promise<UserProfile> {
    const profile = await this.repository.deleteAvatar();

    this.profileState.set(profile);
    this.auth.applyProfileUpdate(profile);

    return profile;
  }

  async changePassword(input: ChangePasswordInput): Promise<void> {
    await this.repository.changePassword(input);
  }

  async loadSessions(): Promise<readonly UserSession[]> {
    const sequence = ++this.sessionsSequence;
    this.sessionsLoadingState.set(true);
    this.sessionsErrorState.set(null);

    try {
      const sessions = await this.repository.getSessions();

      if (sequence !== this.sessionsSequence) {
        return sessions;
      }

      this.sessionsState.set(sessions);
      return sessions;
    } catch (error) {
      if (sequence === this.sessionsSequence) {
        this.sessionsErrorState.set(toUserMessage(error, 'Unable to load your sessions.'));
      }

      throw error;
    } finally {
      if (sequence === this.sessionsSequence) {
        this.sessionsLoadingState.set(false);
      }
    }
  }

  async revokeSession(deviceId: string): Promise<void> {
    await this.repository.revokeSession(deviceId);

    const current = this.sessionsState();

    if (current !== null) {
      this.sessionsState.set(current.filter((session) => session.deviceId !== deviceId));
    }
  }

  async follow(userId: string): Promise<FollowResult> {
    const result = await this.repository.follow(userId);
    this.applyFollowResult(userId, result);
    return result;
  }

  async unfollow(userId: string): Promise<FollowResult> {
    const result = await this.repository.unfollow(userId);
    this.applyFollowResult(userId, result);
    return result;
  }

  async loadFollowers(userId: string): Promise<readonly FollowUser[]> {
    return this.fetchFollows(userId, 1, false, 'followers');
  }

  async loadMoreFollowers(userId: string): Promise<void> {
    const current = this.followersState();
    if (current === null || current.items.length >= current.totalCount) {
      return;
    }
    await this.fetchFollows(userId, current.page + 1, true, 'followers');
  }

  async loadFollowing(userId: string): Promise<readonly FollowUser[]> {
    return this.fetchFollows(userId, 1, false, 'following');
  }

  async loadMoreFollowing(userId: string): Promise<void> {
    const current = this.followingState();
    if (current === null || current.items.length >= current.totalCount) {
      return;
    }
    await this.fetchFollows(userId, current.page + 1, true, 'following');
  }

  /** Revokes every session including this one and clears the local session. */
  async revokeAllSessions(): Promise<void> {
    await this.auth.logoutAll();
    this.sessionsState.set([]);
    this.profileState.set(null);
    this.followersState.set(null);
    this.followingState.set(null);
    this.followingUserId = null;
  }

  private async fetchFollows(
    userId: string,
    page: number,
    append: boolean,
    kind: 'followers' | 'following',
  ): Promise<readonly FollowUser[]> {
    const isFollowers = kind === 'followers';
    const sequence = isFollowers ? ++this.followersSequence : ++this.followingSequence;
    const loadingState = isFollowers ? this.followersLoadingState : this.followingLoadingState;
    const errorState = isFollowers ? this.followersErrorState : this.followingErrorState;
    const state = isFollowers ? this.followersState : this.followingState;

    loadingState.set(true);
    errorState.set(null);

    try {
      const result = isFollowers
        ? await this.repository.getFollowers(userId, page, FOLLOW_PAGE_SIZE)
        : await this.repository.getFollowing(userId, page, FOLLOW_PAGE_SIZE);

      if (sequence !== (isFollowers ? this.followersSequence : this.followingSequence)) {
        return result.items;
      }

      if (!isFollowers) {
        this.followingUserId = userId;
      }

      if (!append) {
        state.set(result);
        return result.items;
      }

      const current = state();
      const knownIds = new Set((current?.items ?? []).map((item) => item.userId));
      const merged = [
        ...(current?.items ?? []),
        ...result.items.filter((item) => !knownIds.has(item.userId)),
      ];

      state.set({ ...result, items: merged });
      return merged;
    } catch (error) {
      if (sequence === (isFollowers ? this.followersSequence : this.followingSequence)) {
        errorState.set(
          toUserMessage(error, `Unable to load your ${isFollowers ? 'followers' : 'following list'}.`),
        );
      }

      throw error;
    } finally {
      if (sequence === (isFollowers ? this.followersSequence : this.followingSequence)) {
        loadingState.set(false);
      }
    }
  }

  private applyFollowResult(userId: string, result: FollowResult): void {
    const patch = (list: PagedResult<FollowUser>): PagedResult<FollowUser> => ({
      ...list,
      items: list.items.map((item) =>
        item.userId === userId ? { ...item, followedByMe: result.following } : item,
      ),
    });

    const followers = this.followersState();
    if (followers !== null) {
      this.followersState.set(patch(followers));
    }

    const following = this.followingState();
    if (following === null) {
      return;
    }

    const isOwnFollowingList = this.followingUserId === this.auth.user()?.id;

    if (isOwnFollowingList && !result.following) {
      const hadRow = following.items.some((item) => item.userId === userId);

      this.followingState.set({
        ...following,
        items: following.items.filter((item) => item.userId !== userId),
        totalCount: hadRow ? Math.max(0, following.totalCount - 1) : following.totalCount,
      });
      return;
    }

    this.followingState.set(patch(following));
  }
}
