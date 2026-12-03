import { toAuthUser } from './jwt-claims.mapper';

describe('toAuthUser', () => {
  it('maps short ASP.NET JWT claim names', () => {
    const accessToken = createToken({
      nameid: 'user-1',
      unique_name: 'Ada',
      email: 'ada@example.com',
      role: 'ADMIN',
    });

    expect(toAuthUser(accessToken)).toEqual({
      id: 'user-1',
      displayName: 'Ada',
      email: 'ada@example.com',
      roles: ['ADMIN'],
      profileImageUrl: null,
    });
  });

  it('maps long ClaimTypes names and role arrays', () => {
    const accessToken = createToken({
      'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier': 'user-2',
      'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name': 'Grace',
      'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress': 'grace@example.com',
      'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': ['ADMIN', 'USER'],
    });

    expect(toAuthUser(accessToken)).toEqual({
      id: 'user-2',
      displayName: 'Grace',
      email: 'grace@example.com',
      roles: ['ADMIN', 'USER'],
      profileImageUrl: null,
    });
  });

  it('rejects a token without a user identifier', () => {
    const accessToken = createToken({ email: 'nobody@example.com' });

    expect(() => toAuthUser(accessToken)).toThrow(
      'Access token does not contain a user identifier.',
    );
  });
});

function createToken(payload: Record<string, unknown>): string {
  return `${encode({ alg: 'none', typ: 'JWT' })}.${encode(payload)}.signature`;
}

function encode(value: unknown): string {
  return btoa(JSON.stringify(value))
    .replace(/\+/g, '-')
    .replace(/\//g, '_')
    .replace(/=+$/, '');
}
