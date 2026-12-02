import { AuthUser } from './auth-user';

export interface AuthTokens {
  readonly accessToken: string;
  readonly accessTokenExpiresAtUtc: Date;
  readonly refreshToken: string;
  readonly refreshTokenExpiresAtUtc: Date;
}

export interface AuthSession {
  readonly tokens: AuthTokens;
  readonly user: AuthUser;
}
