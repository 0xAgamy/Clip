import { AuthUser } from '@domain/auth/auth-user';

/**
 * Rebuilds UI user state from an access token. The API remains the authority
 * for authorization; these claims only drive display and route guards.
 */
export abstract class AccessTokenParser {
  abstract parse(accessToken: string): AuthUser;
}
