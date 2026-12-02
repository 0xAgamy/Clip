import { computed, Injectable, signal } from '@angular/core';
import { AuthSession } from '@domain/auth/auth-session';
import { AuthUser } from '@domain/auth/auth-user';
import { ADMIN_ROLE } from '@domain/auth/role';

@Injectable({ providedIn: 'root' })
export class AuthSessionStore {
  private readonly session = signal<AuthSession | null>(null);

  readonly current = this.session.asReadonly();
  readonly user = computed<AuthUser | null>(() => this.session()?.user ?? null);
  readonly accessToken = computed<string | null>(
    () => this.session()?.tokens.accessToken ?? null,
  );
  readonly isAuthenticated = computed(() => this.session() !== null);
  readonly isAdmin = computed(
    () => this.session()?.user.roles.includes(ADMIN_ROLE) ?? false,
  );

  setSession(session: AuthSession): void {
    this.session.set(session);
  }

  clear(): void {
    this.session.set(null);
  }
}
