import { inject } from '@angular/core';
import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { catchError, switchMap, throwError } from 'rxjs';
import { ApiConfigService } from '../config/api-config.service';
import { AuthService } from './auth.service';
import { SKIP_AUTH } from './auth.tokens';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const authService = inject(AuthService);
  const apiConfig = inject(ApiConfigService);

  const targetsApi = request.url.startsWith(apiConfig.apiBaseUrl);
  const skipAuth = request.context.get(SKIP_AUTH);

  const token = authService.accessTokenSnapshot;
  const authedRequest =
    targetsApi && !skipAuth && token
      ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
      : request;

  return next(authedRequest).pipe(
    catchError((error: unknown) => {
      const isUnauthorized = error instanceof HttpErrorResponse && error.status === 401;

      if (!isUnauthorized || !targetsApi || skipAuth) {
        return throwError(() => error);
      }

      return authService.ensureFreshToken().pipe(
        switchMap((user) => {
          if (!user) {
            authService.redirectToLogin();
            return throwError(() => error);
          }

          const retriedRequest = request.clone({
            setHeaders: { Authorization: `Bearer ${authService.accessTokenSnapshot}` },
          });

          return next(retriedRequest);
        }),
      );
    }),
  );
};
