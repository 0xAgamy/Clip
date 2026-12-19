import { inject, Injectable } from '@angular/core';
import { ApiError } from '@application/common/api-error';
import { AuthSession, AuthTokens } from '@domain/auth/auth-session';
import { AuthUser } from '@domain/auth/auth-user';
import { UserProfile } from '@domain/users/user-profile';
import {
  LoginInput,
  RegisterInput,
  RegistrationChallenge,
  ResetPasswordInput,
  VerifyEmailInput,
} from './auth.models';
import { AccessTokenParser } from './ports/access-token.parser';
import { AuthRepository } from './ports/auth.repository';
import { AuthTokenStorage } from './ports/auth-token-storage';
import { DeviceIdentity } from './ports/device-identity';
import { AuthSessionStore } from './auth-session.store';

@Injectable({ providedIn: 'root' })
export class AuthFacade {
  private readonly repository = inject(AuthRepository);
  private readonly tokenStorage = inject(AuthTokenStorage);
  private readonly deviceIdentity = inject(DeviceIdentity);
  private readonly tokenParser = inject(AccessTokenParser);
  private readonly store = inject(AuthSessionStore);

  private refreshPromise?: Promise<boolean>;

  readonly user = this.store.user;
  readonly accessToken = this.store.accessToken;
  readonly isAuthenticated = this.store.isAuthenticated;
  readonly isAdmin = this.store.isAdmin;

  /**
   * Restores a session from the persisted refresh token before routing starts.
   * Invalid tokens are discarded; transient failures keep the token for a
   * later retry.
   */
  async restoreSession(): Promise<void> {
    const refreshToken = this.tokenStorage.read();
    if (!refreshToken) {
      return;
    }

    try {
      this.acceptTokens(await this.repository.refresh(refreshToken));
    } catch (error) {
      if (!this.isTransient(error)) {
        this.clearSession();
      }
    }
  }

  async login(input: LoginInput): Promise<AuthUser> {
    const device = this.deviceIdentity.get();
    const session = await this.repository.login({
      email: input.email.trim(),
      password: input.password,
      deviceId: device.id,
      deviceName: device.name,
      deviceType: device.type,
    });

    this.acceptSession(session);
    return session.user;
  }

  async register(input: RegisterInput): Promise<RegistrationChallenge> {
    return this.repository.register({
      ...input,
      userName: input.userName.trim(),
      email: input.email.trim(),
    });
  }

  async verifyEmail(input: VerifyEmailInput): Promise<void> {
    await this.repository.verifyEmail(input);
  }

  async resendOtp(email: string): Promise<RegistrationChallenge> {
    return this.repository.resendOtp(email.trim());
  }

  async forgotPassword(email: string): Promise<void> {
    await this.repository.forgotPassword(email.trim());
  }

  async resetPassword(input: ResetPasswordInput): Promise<void> {
    await this.repository.resetPassword(input);
  }

  async logout(): Promise<void> {
    const refreshToken = this.tokenStorage.read();
    this.clearSession();

    if (!refreshToken) {
      return;
    }

    try {
      await this.repository.logout(refreshToken);
    } catch {
      // Local session is already gone; remote revocation is best effort.
    }
  }

  async deleteAccount(password: string): Promise<void> {
    await this.repository.deleteAccount(password);
    this.clearSession();
  }

  async logoutAll(): Promise<void> {
    try {
      // The access token is still needed for this call, so clear afterwards.
      await this.repository.logoutAll();
    } catch {
      // Local session is cleared either way; remote revocation is best effort.
    }

    this.clearSession();
  }

  /**
   * Reflects a profile edit in the session user immediately. JWT claims would
   * otherwise keep showing the old display name until the token refreshes, and
   * presigned avatar URLs are never embedded in tokens.
   */
  applyProfileUpdate(profile: UserProfile): void {
    this.store.updateUser({
      displayName: profile.displayName,
      profileImageUrl: profile.profileImageUrl,
    });
  }

  /**
   * Shares one in-flight refresh because refresh-token rotation is stateful.
   * Two parallel refreshes with the same token could revoke the session.
   */
  refreshSession(): Promise<boolean> {
    this.refreshPromise ??= this.performRefresh().finally(() => {
      this.refreshPromise = undefined;
    });

    return this.refreshPromise;
  }

  private async performRefresh(): Promise<boolean> {
    const refreshToken = this.tokenStorage.read();
    if (!refreshToken) {
      this.store.clear();
      return false;
    }

    try {
      this.acceptTokens(await this.repository.refresh(refreshToken));
      return true;
    } catch (error) {
      if (!this.isTransient(error)) {
        this.clearSession();
      }
      return false;
    }
  }

  private acceptSession(session: AuthSession): void {
    this.store.setSession(session);
    this.tokenStorage.write(session.tokens.refreshToken);
  }

  private acceptTokens(tokens: AuthTokens): void {
    const parsed = this.tokenParser.parse(tokens.accessToken);
    const previous = this.store.user();

    // Access tokens carry no picture claim (presigned URLs expire), so keep the
    // avatar captured at login/profile update across refreshes.
    const user: AuthUser = {
      ...parsed,
      profileImageUrl: parsed.profileImageUrl ?? previous?.profileImageUrl ?? null,
    };

    this.store.setSession({ tokens, user });
    this.tokenStorage.write(tokens.refreshToken);
  }

  private clearSession(): void {
    this.store.clear();
    this.tokenStorage.clear();
  }

  private isTransient(error: unknown): boolean {
    return error instanceof ApiError && error.kind === 'network';
  }
}
