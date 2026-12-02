/**
 * Auth endpoints that must not receive an access token and must never trigger
 * a refresh attempt. `delete-account` and `logout-all` are intentionally absent:
 * they are authenticated and can participate in refresh.
 */
export const AUTH_WITHOUT_SESSION_PATHS = [
  '/api/auth/login',
  '/api/auth/register',
  '/api/auth/resend-otp',
  '/api/auth/verify-email',
  '/api/auth/refresh-token',
  '/api/auth/forgot-password',
  '/api/auth/reset-password',
  '/api/auth/logout',
] as const;

export function isSessionlessAuthPath(url: string): boolean {
  const path = url.toLowerCase();
  return AUTH_WITHOUT_SESSION_PATHS.some((endpoint) => path.includes(endpoint));
}
