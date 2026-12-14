import { inject, Injectable, signal } from '@angular/core';
import { AuthFacade } from '@application/auth/auth.facade';
import { toUserMessage } from '@application/common/to-user-message';
import { ChangePasswordInput, UpdateProfileInput, UserProfile } from '@domain/users/user-profile';
import { UserSession } from '@domain/users/user-session';
import { UserRepository } from './ports/user.repository';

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

  /** Guards against slow responses overwriting newer state. */
  private profileSequence = 0;
  private sessionsSequence = 0;

  readonly profile = this.profileState.asReadonly();
  readonly profileLoading = this.profileLoadingState.asReadonly();
  readonly profileError = this.profileErrorState.asReadonly();
  readonly sessions = this.sessionsState.asReadonly();
  readonly sessionsLoading = this.sessionsLoadingState.asReadonly();
  readonly sessionsError = this.sessionsErrorState.asReadonly();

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

  /** Revokes every session including this one and clears the local session. */
  async revokeAllSessions(): Promise<void> {
    await this.auth.logoutAll();
    this.sessionsState.set([]);
    this.profileState.set(null);
  }
}
