import { TranslateService } from '@ngx-translate/core';
import { isWriteConflict, writeErrorMessage } from './write-conflict';

/**
 * The client half of the §51 concurrency contract (HIS-128).
 *
 * The bug these tests pin: `errorInterceptor` throws an `AppError`, which has `status`, `title` and
 * `detail` and **no `message`**. Every page reads `error?.message`, so a 409's "somebody else
 * changed this" never reached a user -- they saw "could not save" and pressed the button again.
 */
describe('writeErrorMessage', () => {
  const translate = { instant: (key: string) => key } as unknown as TranslateService;

  function appError(status: number) {
    return { status, title: 'Record.ConcurrencyConflict', detail: 'Reload and try again.', correlationId: null };
  }

  it('recognises a 409 as a write conflict, and nothing else', () => {
    expect(isWriteConflict(appError(409))).toBe(true);
    expect(isWriteConflict(appError(400))).toBe(false);
    expect(isWriteConflict(appError(500))).toBe(false);
  });

  it('is not fooled by something that merely has a status', () => {
    // A genuine JS exception, or a raw HttpErrorResponse that never went through the interceptor.
    expect(isWriteConflict({ status: 409 })).toBe(false);
    expect(isWriteConflict(new Error('boom'))).toBe(false);
    expect(isWriteConflict(null)).toBe(false);
    expect(isWriteConflict(undefined)).toBe(false);
  });

  it('tells the user to reload on a conflict, in their own language', () => {
    // Translated here rather than passed through: the server writes that sentence in English only.
    expect(writeErrorMessage(translate, appError(409), 'kits.reconcileError')).toBe('common.changedBySomeoneElse');
  });

  it('leaves every other failure exactly as the page had it', () => {
    expect(writeErrorMessage(translate, appError(422), 'kits.reconcileError')).toBe('kits.reconcileError');
    expect(writeErrorMessage(translate, new Error('offline'), 'kits.reconcileError')).toBe('kits.reconcileError');

    // Some pages clear their banner instead of showing a fallback; null survives.
    expect(writeErrorMessage(translate, appError(500), null)).toBeNull();
  });
});
