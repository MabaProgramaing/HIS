import { HttpInterceptorFn } from '@angular/common/http';

export const CORRELATION_ID_HEADER = 'X-Correlation-Id';

function generateCorrelationId(): string {
  return typeof crypto.randomUUID === 'function'
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(16).slice(2)}`;
}

/** Stamps every request with a fresh correlation id, echoed by the backend's ProblemDetails traceId. */
export const correlationIdInterceptor: HttpInterceptorFn = (request, next) => {
  const correlationId = generateCorrelationId();

  return next(
    request.clone({
      setHeaders: { [CORRELATION_ID_HEADER]: correlationId },
      context: request.context,
    }),
  );
};
