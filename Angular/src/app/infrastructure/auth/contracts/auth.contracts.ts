export interface LoginRequestContract {
  readonly email: string;
  readonly password: string;
  readonly deviceId: string;
  readonly deviceName?: string;
  readonly deviceType?: string;
}

export interface LoginResponseContract {
  readonly accessToken: string;
  readonly accessTokenExpiresAtUtc: string;
  readonly refreshToken: string;
  readonly refreshTokenExpiresAtUtc: string;
  readonly userId: string;
  readonly displayName: string;
  readonly email: string;
  readonly profileImageUrl: string | null;
  readonly roles: string[];
}

export interface RegisterRequestContract {
  readonly userName: string;
  readonly email: string;
  readonly password: string;
  /**
   * Mirrors the current backend property name. Once
   * RegisterRequestDto.ConfirmPasswod is corrected, rename this field too.
   */
  readonly confirmPasswod: string;
}

export interface RegisterResponseContract {
  readonly email: string;
  readonly otpExpiresAtUtc: string;
  readonly resendAvailableAtUtc: string;
}

export interface RefreshTokenRequestContract {
  readonly refreshToken: string;
}

export interface RefreshTokenResponseContract {
  readonly accessToken: string;
  readonly accessTokenExpiresAtUtc: string;
  readonly refreshToken: string;
  readonly refreshTokenExpiresAtUtc: string;
}

export interface LogoutRequestContract {
  readonly refreshToken: string;
}

export interface VerifyEmailRequestContract {
  readonly email: string;
  readonly otp: string;
}

export interface ResendOtpRequestContract {
  readonly email: string;
}

export interface ForgotPasswordRequestContract {
  readonly email: string;
}

export interface ResetPasswordRequestContract {
  readonly email: string;
  readonly code: string;
  readonly newPassword: string;
  readonly confirmPassword: string;
}

export interface DeleteAccountRequestContract {
  readonly password: string;
}
