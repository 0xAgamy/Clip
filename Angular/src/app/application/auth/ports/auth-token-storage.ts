export abstract class AuthTokenStorage {
  abstract read(): string | null;

  abstract write(refreshToken: string): void;

  abstract clear(): void;
}
