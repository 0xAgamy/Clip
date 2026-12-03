export interface LoginInput {
  readonly email: string;
  readonly password: string;
}

export interface AuthLoginRequest extends LoginInput {
  readonly deviceId: string;
  readonly deviceName?: string;
  readonly deviceType?: string;
}

export interface RegisterInput {
  readonly userName: string;
  readonly email: string;
  readonly password: string;
  readonly confirmPassword: string;
}

export interface VerifyEmailInput {
  readonly email: string;
  readonly otp: string;
}

export interface ResetPasswordInput {
  readonly email: string;
  readonly code: string;
  readonly newPassword: string;
  readonly confirmPassword: string;
}

export interface RegistrationChallenge {
  readonly email: string;
  readonly otpExpiresAtUtc: Date;
  readonly resendAvailableAtUtc: Date;
}
