import { AuthSession, AuthTokens } from '@domain/auth/auth-session';
import {
  AuthLoginRequest,
  RegisterInput,
  RegistrationChallenge,
  ResetPasswordInput,
  VerifyEmailInput,
} from '@application/auth/auth.models';

export abstract class AuthRepository {
  abstract login(input: AuthLoginRequest): Promise<AuthSession>;

  abstract register(input: RegisterInput): Promise<RegistrationChallenge>;

  abstract verifyEmail(input: VerifyEmailInput): Promise<void>;

  abstract resendOtp(email: string): Promise<RegistrationChallenge>;

  abstract refresh(refreshToken: string): Promise<AuthTokens>;

  abstract logout(refreshToken: string): Promise<void>;

  abstract forgotPassword(email: string): Promise<void>;

  abstract resetPassword(input: ResetPasswordInput): Promise<void>;

  abstract deleteAccount(password: string): Promise<void>;

  abstract logoutAll(): Promise<void>;
}
