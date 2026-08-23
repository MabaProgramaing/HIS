import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';
import type { AppError } from './app-error.model';

interface ProblemDetailsBody {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]> | unknown[];
  traceId?: string;
}

/** Normalizes the backend's RFC 7807 ProblemDetails responses into a consistent AppError. */
export const errorInterceptor: HttpInterceptorFn = (request, next) =>
  next(request).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse)) {
        return throwError(() => error);
      }

      const body = (error.error ?? {}) as ProblemDetailsBody;

      const appError: AppError = {
        status: error.status,
        title: body.title ?? error.statusText ?? 'Request failed',
        detail: body.detail ?? 'An unexpected error occurred. Please try again.',
        errors: body.errors,
        correlationId: body.traceId ?? error.headers.get('X-Correlation-Id'),
      };

      return throwError(() => appError);
    }),
  );
