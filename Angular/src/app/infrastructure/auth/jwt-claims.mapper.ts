import { AuthUser } from '@domain/auth/auth-user';

type JwtPayload = Record<string, unknown>;

const ID_CLAIMS = [
  'nameid',
  'sub',
  'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier',
] as const;

const NAME_CLAIMS = [
  'unique_name',
  'name',
  'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name',
] as const;

const EMAIL_CLAIMS = [
  'email',
  'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress',
] as const;

const ROLE_CLAIMS = [
  'role',
  'roles',
  'http://schemas.microsoft.com/ws/2008/06/identity/claims/role',
] as const;

const PROFILE_IMAGE_CLAIMS = [
  'picture',
  'profile_image_url',
  'profileImageUrl',
] as const;

/**
 * Rebuilds the UI user from access-token claims. ASP.NET may emit either the
 * short JWT names (nameid, unique_name, role) or long ClaimTypes URIs, so the
 * mapper accepts both.
 */
export function toAuthUser(accessToken: string): AuthUser {
  const payload = decodeJwtPayload(accessToken);
  const id = readString(payload, ID_CLAIMS);

  if (!id) {
    throw new Error('Access token does not contain a user identifier.');
  }

  const email = readString(payload, EMAIL_CLAIMS) ?? '';
  return {
    id,
    displayName: readString(payload, NAME_CLAIMS) ?? email,
    email,
    roles: readRoles(payload),
    profileImageUrl: readString(payload, PROFILE_IMAGE_CLAIMS),
  };
}

function decodeJwtPayload(accessToken: string): JwtPayload {
  const segments = accessToken.split('.');
  if (segments.length < 2) {
    throw new Error('Access token is not a valid JWT.');
  }

  const payload = JSON.parse(decodeBase64Url(segments[1])) as unknown;
  if (typeof payload !== 'object' || payload === null || Array.isArray(payload)) {
    throw new Error('Access token payload is not an object.');
  }

  return payload as JwtPayload;
}

function decodeBase64Url(segment: string): string {
  const normalized = segment.replace(/-/g, '+').replace(/_/g, '/');
  const padded = normalized.padEnd(Math.ceil(normalized.length / 4) * 4, '=');
  const binary = atob(padded);
  const bytes = Uint8Array.from(binary, (character) => character.charCodeAt(0));
  return new TextDecoder().decode(bytes);
}

function readString(
  payload: JwtPayload,
  keys: readonly string[],
): string | null {
  for (const key of keys) {
    const value = payload[key];
    if (typeof value === 'string' && value.trim().length > 0) {
      return value;
    }
  }

  return null;
}

function readRoles(payload: JwtPayload): string[] {
  const roles = new Set<string>();

  for (const key of ROLE_CLAIMS) {
    const value = payload[key];
    if (typeof value === 'string') {
      roles.add(value);
    } else if (Array.isArray(value)) {
      for (const role of value) {
        if (typeof role === 'string') {
          roles.add(role);
        }
      }
    }
  }

  return [...roles];
}
