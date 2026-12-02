import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { API_BASE_URL } from '@application/common/api-base-url.token';
import { AuthFacade } from '@application/auth/auth.facade';
import { AuthSessionStore } from '@application/auth/auth-session.store';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { isApiUrl } from './api-request';
import { isSessionlessAuthPath } from './auth-endpoints';

export const refreshTokenInterceptor: HttpInterceptorFn = (request, next) => {
  const facade = inject(AuthFacade);
  const store = inject(AuthSessionStore);
  const router = inject(Router);
  const baseUrl = inject(API_BASE_URL);

  return next(request).pipe(
    catchError((error: unknown) => {
      if (
        !(error instanceof HttpErrorResponse) ||
        error.status !== 401 ||
        !shouldAttemptRefresh(request.url, baseUrl)
      ) {
        return throwError(() => error);
      }

      return from(facade.refreshSession()).pipe(
        switchMap((refreshed) => {
          const token = store.accessToken();
          if (!refreshed || !token) {
            // A transient refresh failure keeps the session for a later retry.
            // Only redirect once the facade has actually cleared it.
            if (!store.isAuthenticated()) {
              redirectToLogin(router);
            }
            return throwError(() => error);
          }

          return next(
            request.clone({
              setHeaders: { Authorization: `Bearer ${token}` },
            }),
          );
        }),
      );
    }),
  );
};

function shouldAttemptRefresh(url: string, baseUrl: string): boolean {
  return isApiUrl(url, baseUrl) && !isSessionlessAuthPath(url);
}

function redirectToLogin(router: Router): void {
  if (router.url.startsWith('/auth/')) {
    return;
  }

  void router.navigate(['/auth/login'], {
    queryParams: { returnUrl: router.url },
  });
}
