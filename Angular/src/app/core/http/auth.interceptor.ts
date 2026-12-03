import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { API_BASE_URL } from '@application/common/api-base-url.token';
import { AuthSessionStore } from '@application/auth/auth-session.store';
import { isApiUrl } from './api-request';
import { isSessionlessAuthPath } from './auth-endpoints';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const token = inject(AuthSessionStore).accessToken();
  const baseUrl = inject(API_BASE_URL);

  if (!token || !isApiUrl(request.url, baseUrl) || isSessionlessAuthPath(request.url)) {
    return next(request);
  }

  return next(
    request.clone({
      setHeaders: { Authorization: `Bearer ${token}` },
    }),
  );
};
