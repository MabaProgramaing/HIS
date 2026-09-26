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

/**
 * Normalizes the backend's RFC 7807 ProblemDetails responses into a consistent AppError.
 *
 * <p>
 * <b>This is the one place the user-facing sentence is chosen (HIS-171).</b> The alternative was to
 * expose a mapper from `his-shared` and adopt it at every call site; that would have meant editing 121
 * sites in `his-pharmacy` alone and leaving the other apps to be swept one by one, to reach the same
 * answer. Adding the field here is one change, it is additive so no app that ignores it can break, and
 * it fixes every caller that already reads `error?.message` — which is all of them.
 * </p>
 */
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
        // Deliberately the body's own detail, not the filler above it: a page that gets no sentence from
        // the server must fall through to its own, which is more specific than anything generic here.
        message: body.detail,
        errors: body.errors,
        correlationId: body.traceId ?? error.headers.get('X-Correlation-Id'),
      };

      return throwError(() => appError);
    }),
  );
