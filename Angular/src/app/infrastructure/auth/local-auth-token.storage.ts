import { Injectable } from '@angular/core';
import { AuthTokenStorage } from '@application/auth/ports/auth-token-storage';

const REFRESH_TOKEN_KEY = 'clips.auth.refresh';

@Injectable({ providedIn: 'root' })
export class LocalAuthTokenStorage implements AuthTokenStorage {
  read(): string | null {
    return this.storage?.getItem(REFRESH_TOKEN_KEY) ?? null;
  }

  write(refreshToken: string): void {
    try {
      this.storage?.setItem(REFRESH_TOKEN_KEY, refreshToken);
    } catch {
      // Storage can be unavailable in private mode or when quota is exhausted.
    }
  }

  clear(): void {
    try {
      this.storage?.removeItem(REFRESH_TOKEN_KEY);
    } catch {
      // Nothing else can be done if storage access is denied.
    }
  }

  private get storage(): Storage | null {
    try {
      return typeof localStorage === 'undefined' ? null : localStorage;
    } catch {
      return null;
    }
  }
}
