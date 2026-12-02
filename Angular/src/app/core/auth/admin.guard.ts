import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthSessionStore } from '@application/auth/auth-session.store';

export const adminGuard: CanActivateFn = (_, state) => {
  const store = inject(AuthSessionStore);
  const router = inject(Router);

  if (store.isAdmin()) {
    return true;
  }

  if (store.isAuthenticated()) {
    return router.createUrlTree(['/']);
  }

  return router.createUrlTree(['/auth/login'], {
    queryParams: { returnUrl: state.url },
  });
};
