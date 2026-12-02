import { Params } from '@angular/router';

export const DEFAULT_RETURN_URL = '/';

export function safeReturnUrl(value: string | null | undefined): string {
  if (!value || !value.startsWith('/') || value.startsWith('//')) {
    return DEFAULT_RETURN_URL;
  }

  const hasUnsafeCharacter =
    value.includes('\\') ||
    [...value].some((character) => character.charCodeAt(0) < 0x20);

  return hasUnsafeCharacter ? DEFAULT_RETURN_URL : value;
}

export function withReturnUrl(params: Params, returnUrl: string): Params {
  return returnUrl === DEFAULT_RETURN_URL ? params : { ...params, returnUrl };
}
