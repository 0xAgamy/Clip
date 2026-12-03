import { RegistrationChallenge } from '@application/auth/auth.models';
import { AuthSession, AuthTokens } from '@domain/auth/auth-session';
import {
  LoginResponseContract,
  RefreshTokenResponseContract,
  RegisterResponseContract,
} from './contracts/auth.contracts';

export function toAuthSession(contract: LoginResponseContract): AuthSession {
  return {
    tokens: {
      accessToken: contract.accessToken,
      accessTokenExpiresAtUtc: new Date(contract.accessTokenExpiresAtUtc),
      refreshToken: contract.refreshToken,
      refreshTokenExpiresAtUtc: new Date(contract.refreshTokenExpiresAtUtc),
    },
    user: {
      id: contract.userId,
      displayName: contract.displayName,
      email: contract.email,
      roles: contract.roles,
      profileImageUrl: contract.profileImageUrl,
    },
  };
}

export function toAuthTokens(contract: RefreshTokenResponseContract): AuthTokens {
  return {
    accessToken: contract.accessToken,
    accessTokenExpiresAtUtc: new Date(contract.accessTokenExpiresAtUtc),
    refreshToken: contract.refreshToken,
    refreshTokenExpiresAtUtc: new Date(contract.refreshTokenExpiresAtUtc),
  };
}

export function toRegistrationChallenge(
  contract: RegisterResponseContract,
): RegistrationChallenge {
  return {
    email: contract.email,
    otpExpiresAtUtc: new Date(contract.otpExpiresAtUtc),
    resendAvailableAtUtc: new Date(contract.resendAvailableAtUtc),
  };
}
