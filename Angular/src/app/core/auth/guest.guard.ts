import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthSessionStore } from '@application/auth/auth-session.store';

export const guestGuard: CanActivateFn = (route) => {
  const store = inject(AuthSessionStore);
  const router = inject(Router);

  if (!store.isAuthenticated()) {
    return true;
  }

  const returnUrl = route.queryParamMap.get('returnUrl');
  return router.parseUrl(isSafeInternalPath(returnUrl) ? returnUrl : '/');
};

function isSafeInternalPath(path: string | null): path is string {
  return path !== null && path.startsWith('/') && !path.startsWith('//');
}
