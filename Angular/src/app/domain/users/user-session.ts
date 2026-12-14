export interface UserSession {
  readonly deviceId: string;
  readonly deviceName: string | null;
  readonly deviceType: string | null;
  readonly createdAtUtc: Date;
  readonly lastUsedAtUtc: Date;
  readonly expiresAtUtc: Date;
  readonly isCurrent: boolean;
}
