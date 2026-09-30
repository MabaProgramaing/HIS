import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { firstValueFrom, of, throwError } from 'rxjs';
import type { AppError } from './app-error.model';
import { errorInterceptor } from './error.interceptor';

/**
 * The interceptor is where a failed request becomes something a page can show (HIS-171).
 *
 * <p>
 * <b>The defect these tests pin.</b> Every page in the repository reports a failure as
 * `error?.message || <its own fallback>`, and `AppError` had no `message` — so the expression was
 * <em>always</em> the fallback, in 121 places in `his-pharmacy` alone. The server had been sending good
 * sentences the whole time and no user had ever seen one.
 * </p>
 */
describe('errorInterceptor (HIS-171)', () => {
  function intercept(error: unknown): Promise<AppError> {
    const request = { url: '/api/test' } as never;

    return firstValueFrom(errorInterceptor(request, () => throwError(() => error)))
      .then(() => {
        throw new Error('the interceptor was expected to rethrow');
      })
      .catch((thrown: AppError) => thrown);
  }

  function problem(status: number, body: unknown): HttpErrorResponse {
    return new HttpErrorResponse({
      status,
      statusText: 'Conflict',
      error: body,
      headers: new HttpHeaders({ 'X-Correlation-Id': 'corr-1' }),
    });
  }

  it('carries the server sentence as `message`, which is what every page reads', async () => {
    const appError = await intercept(
      problem(409, {
        title: 'Record.ConcurrencyConflict',
        detail: 'This record was changed by someone else since you loaded it. Reload and try again.',
      }),
    );

    expect(appError.message).toBe(
      'This record was changed by someone else since you loaded it. Reload and try again.',
    );
  });

  it('leaves `message` undefined when the server sent no sentence', async () => {
    // The load-bearing case for the OPTIONAL field: `error?.message || page fallback` must still reach
    // the page's own specific text. Putting generic filler here would replace every page's better
    // sentence with a worse one, everywhere, silently.
    const appError = await intercept(problem(500, {}));

    expect(appError.message).toBeUndefined();
    expect(appError.detail).toBe('An unexpected error occurred. Please try again.');
  });

  it('does not put the error CODE in `message`', async () => {
    // `title` is `error.Code` from ResultExtensions.Problem -- a machine string. Showing it to a
    // pharmacist would read as "Destruction.WrongStatus", and composing title and detail would prefix
    // every message with it.
    const appError = await intercept(problem(409, { title: 'Destruction.WrongStatus' }));

    expect(appError.title).toBe('Destruction.WrongStatus');
    expect(appError.message).toBeUndefined();
  });

  it('still normalises status, title, detail and the correlation id', async () => {
    const appError = await intercept(
      problem(400, { title: 'Validation.Failed', detail: 'Quantity must be greater than zero.', traceId: 'trace-9' }),
    );

    expect(appError.status).toBe(400);
    expect(appError.title).toBe('Validation.Failed');
    expect(appError.detail).toBe('Quantity must be greater than zero.');
    expect(appError.correlationId).toBe('trace-9');
  });

  it('falls back to the response header for the correlation id', async () => {
    const appError = await intercept(problem(500, { title: 'Server.Error' }));

    expect(appError.correlationId).toBe('corr-1');
  });

  it('passes a non-HTTP failure through untouched', async () => {
    // A genuine JS exception must not be dressed up as an AppError: isAppError() is what tells the
    // global handler a render crash from a failed request.
    const boom = new Error('boom');

    await expect(intercept(boom)).resolves.toBe(boom);
  });

  it('does nothing to a successful response', async () => {
    const request = { url: '/api/test' } as never;
    const response = { status: 200 } as never;

    await expect(firstValueFrom(errorInterceptor(request, () => of(response)))).resolves.toBe(response);
  });
});
