import { UserRole } from './role';

export interface AuthUser {
  readonly id: string;
  readonly displayName: string;
  readonly email: string;
  readonly roles: readonly UserRole[];
  readonly profileImageUrl: string | null;
}
