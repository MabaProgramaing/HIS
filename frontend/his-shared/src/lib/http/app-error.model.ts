export interface AppError {
  status: number;

  /**
   * The server's error CODE, not a sentence: `ResultExtensions.Problem` puts `error.Code` here, so this
   * is `"Destruction.WrongStatus"` or `"Record.ConcurrencyConflict"`. Useful for branching, never for
   * showing to a user.
   */
  title: string;

  /** The server's sentence, or this client's generic filler when the response carried none. */
  detail: string;

  /**
   * The sentence to show a user — <b>present only when the server actually wrote one</b> (HIS-171).
   *
   * <p>
   * <b>Why this field exists.</b> Every page in this repository reports failures as
   * `error?.message || <its own fallback>`, and `AppError` had no `message` at all — so the expression
   * was always the fallback, and <b>no user has ever seen a sentence the server wrote</b>. The server has
   * been sending good ones the whole time: `GlobalExceptionHandler` answers a concurrency conflict with
   * <em>"This record was changed by someone else since you loaded it. Reload and try again."</em>
   * </p>
   *
   * <p>
   * <b>Why it is optional, and why it is `detail` rather than `title` or a composition of both.</b> It
   * carries the response body's own `detail` and nothing else. `title` is a machine code and would show
   * a pharmacist `"Destruction.WrongStatus"`; composing the two would prefix every message with that
   * code. And it is left <b>undefined</b> when the body carried no detail, so `error?.message || fallback`
   * still reaches the page's own specific text — a generic "an unexpected error occurred" from here would
   * silently replace every page's better sentence with a worse one.
   * </p>
   */
  message?: string;

  errors?: Record<string, string[]> | unknown[];
  correlationId: string | null;
}

/** Distinguishes an `AppError` (an ordinary failed HTTP call, already normalized by `errorInterceptor`)
 * from a genuine uncaught JS exception -- a page that forgets an `error` callback on `.subscribe(...)`
 * lets its failed request reach `GlobalErrorHandler` looking identical to a real render crash otherwise. */
export function isAppError(error: unknown): error is AppError {
  return typeof error === 'object' && error !== null && 'status' in error && 'title' in error && 'detail' in error;
}
