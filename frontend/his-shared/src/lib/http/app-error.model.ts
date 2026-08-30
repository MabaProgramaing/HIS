export interface AppError {
  status: number;
  title: string;
  detail: string;
  errors?: Record<string, string[]> | unknown[];
  correlationId: string | null;
}

/** Distinguishes an `AppError` (an ordinary failed HTTP call, already normalized by `errorInterceptor`)
 * from a genuine uncaught JS exception -- a page that forgets an `error` callback on `.subscribe(...)`
 * lets its failed request reach `GlobalErrorHandler` looking identical to a real render crash otherwise. */
export function isAppError(error: unknown): error is AppError {
  return typeof error === 'object' && error !== null && 'status' in error && 'title' in error && 'detail' in error;
}
