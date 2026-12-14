import { inject, Injectable } from '@angular/core';
import {
  AuthLoginRequest,
  RegisterInput,
  RegistrationChallenge,
  ResetPasswordInput,
  VerifyEmailInput,
} from '@application/auth/auth.models';
import { AuthRepository } from '@application/auth/ports/auth.repository';
import { AuthSession, AuthTokens } from '@domain/auth/auth-session';
import { ApiClient } from '@infrastructure/http/api-client';
import { toAuthSession, toAuthTokens, toRegistrationChallenge } from './auth.mapper';
import {
  LoginResponseContract,
  RefreshTokenResponseContract,
  RegisterResponseContract,
} from './contracts/auth.contracts';

@Injectable({ providedIn: 'root' })
export class HttpAuthRepository implements AuthRepository {
  private readonly api = inject(ApiClient);

  async login(input: AuthLoginRequest): Promise<AuthSession> {
    const contract = await this.api.post<LoginResponseContract>('/api/auth/login', input);
    return toAuthSession(contract);
  }

  async register(input: RegisterInput): Promise<RegistrationChallenge> {
    const contract = await this.api.post<RegisterResponseContract>('/api/auth/register', {
      userName: input.userName,
      email: input.email,
      password: input.password,
      confirmPassword: input.confirmPassword,
    });
    return toRegistrationChallenge(contract);
  }

  async verifyEmail(input: VerifyEmailInput): Promise<void> {
    await this.api.post<null>('/api/auth/verify-email', input);
  }

  async resendOtp(email: string): Promise<RegistrationChallenge> {
    const contract = await this.api.post<RegisterResponseContract>(
      '/api/auth/resend-otp',
      { email },
    );
    return toRegistrationChallenge(contract);
  }

  async refresh(refreshToken: string): Promise<AuthTokens> {
    const contract = await this.api.post<RefreshTokenResponseContract>(
      '/api/auth/refresh-token',
      { refreshToken },
    );
    return toAuthTokens(contract);
  }

  async logout(refreshToken: string): Promise<void> {
    await this.api.post<null>('/api/auth/logout', { refreshToken });
  }

  async forgotPassword(email: string): Promise<void> {
    await this.api.post<null>('/api/auth/forgot-password', { email });
  }

  async resetPassword(input: ResetPasswordInput): Promise<void> {
    await this.api.post<null>('/api/auth/reset-password', input);
  }

  async deleteAccount(password: string): Promise<void> {
    await this.api.delete<null>('/api/auth/account', { password });
  }

  async logoutAll(): Promise<void> {
    await this.api.post<null>('/api/auth/logout-all', {});
  }
}
