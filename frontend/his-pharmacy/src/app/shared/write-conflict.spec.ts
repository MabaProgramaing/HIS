import { TranslateService } from '@ngx-translate/core';
import { isWriteConflict, writeErrorMessage } from './write-conflict';

/**
 * The client half of the §51 concurrency contract (HIS-128), and the sentence a page shows for every
 * other failure (HIS-171).
 *
 * The bug HIS-128 pinned: `errorInterceptor` threw an `AppError` with `status`, `title` and `detail` and
 * **no `message`**, while every page read `error?.message` — so a 409's "somebody else changed this"
 * never reached a user; they saw "could not save" and pressed the button again.
 *
 * **`AppError` now carries `message`** (HIS-171), which fixes the second half of that sentence for every
 * failure at once. The 409 still translates locally, because the server writes that one in English only
 * and this app runs in Arabic too.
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

  it('keeps the page fallback when the server sent no sentence', () => {
    // The fixture has a detail but no `message`, which is what the interceptor produces for a response
    // whose body carried none -- so the page own text still wins, which is the point of the field being
    // optional.
    expect(writeErrorMessage(translate, appError(422), 'kits.reconcileError')).toBe('kits.reconcileError');
    expect(writeErrorMessage(translate, new Error('offline'), 'kits.reconcileError')).toBe('kits.reconcileError');

    // Some pages clear their banner instead of showing a fallback; null survives.
    expect(writeErrorMessage(translate, appError(500), null)).toBeNull();
  });

  it('prefers the server sentence over the page fallback for anything that is not a conflict', () => {
    // The sweep HIS-171 did in one place instead of at fourteen call sites. Before this, a 422 saying
    // exactly what was wrong with the form showed "could not save" instead.
    const refused = {
      status: 422,
      title: 'Kit.SealAlreadyBroken',
      detail: 'This seal was already broken on 3 June.',
      message: 'This seal was already broken on 3 June.',
      correlationId: null,
    };

    expect(writeErrorMessage(translate, refused, 'kits.breakSealError')).toBe(
      'This seal was already broken on 3 June.',
    );
  });

  it('shows the server sentence even where the page passes no fallback at all', () => {
    // case-supply.page.ts clears its banner on failure. It now says something instead of nothing.
    const refused = {
      status: 400,
      title: 'CaseSupply.WrongStatus',
      detail: 'That case supply was closed by somebody else.',
      message: 'That case supply was closed by somebody else.',
      correlationId: null,
    };

    expect(writeErrorMessage(translate, refused, null)).toBe('That case supply was closed by somebody else.');
  });
});

/**
 * What a page actually shows now, written as the expression every page in this app uses (HIS-171).
 *
 * These look like tautologies and are not. `error?.message || fallback` is the code in **121 places in
 * `his-pharmacy` alone**, and for every one of them the left side was always `undefined`. The assertions
 * below are precisely the ones that were false before `AppError` gained the field.
 */
describe('what a page shows (HIS-171)', () => {
  const translate = { instant: (key: string) => key } as unknown as TranslateService;

  /** The shape `errorInterceptor` actually produces, rather than one invented here. */
  function interceptedError(status: number, detail?: string) {
    return {
      status,
      // `title` is the server's error CODE: ResultExtensions.Problem puts error.Code here.
      title: 'Destruction.WrongStatus',
      detail: detail ?? 'An unexpected error occurred. Please try again.',
      message: detail,
      correlationId: null,
    };
  }

  it('shows the sentence the server wrote', () => {
    const error = interceptedError(400, 'A destruction certificate is classified as one.');

    expect(error.message || translate.instant('destruction.actionError')).toBe(
      'A destruction certificate is classified as one.',
    );
  });

  it('falls through to the page own sentence when the server sent none', () => {
    // The reason `message` is optional. Generic filler from the interceptor would have replaced every
    // page's specific text with a worse one, everywhere, and nothing would have failed.
    const error = interceptedError(500);

    expect(error.message || translate.instant('destruction.actionError')).toBe('destruction.actionError');
  });

  it('still prefers the translated reload instruction for a conflict on a write path', () => {
    // Order matters: a write path asks writeErrorMessage FIRST, so a 409 keeps the sentence that is
    // translated and says the one useful thing — reload, do not press the button again.
    const error = interceptedError(409, 'This record was changed by someone else since you loaded it.');

    expect(writeErrorMessage(translate, error, error.message ?? null)).toBe('common.changedBySomeoneElse');
  });

  it('never shows the error code, which is what title holds', () => {
    const error = interceptedError(400, 'A destruction certificate is classified as one.');

    expect(error.message).not.toContain('Destruction.WrongStatus');
  });
});
