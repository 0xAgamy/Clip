import { Injectable } from '@angular/core';
import { AccessTokenParser } from '@application/auth/ports/access-token.parser';
import { AuthUser } from '@domain/auth/auth-user';
import { toAuthUser } from './jwt-claims.mapper';

@Injectable({ providedIn: 'root' })
export class JwtAccessTokenParser implements AccessTokenParser {
  parse(accessToken: string): AuthUser {
    return toAuthUser(accessToken);
  }
}
