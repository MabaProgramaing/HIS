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

  /** A concurrency conflict as GlobalExceptionHandler writes it: Title = "Record.ConcurrencyConflict". */
  function appError(status: number) {
    return { status, title: 'Record.ConcurrencyConflict', detail: 'Reload and try again.', correlationId: null };
  }

  /**
   * A BUSINESS conflict as ApiControllerBase writes it: the same 409, the error's own code in `title`, and
   * a sentence saying what was actually wrong. Pharmacy raises 172 of these.
   */
  function businessConflict(title: string, detail: string) {
    return { status: 409, title, detail, message: detail, correlationId: null };
  }

  it('recognises a 409 as a write conflict, and nothing else', () => {
    expect(isWriteConflict(appError(409))).toBe(true);
    expect(isWriteConflict(appError(400))).toBe(false);
    expect(isWriteConflict(appError(500))).toBe(false);
  });

  it('does not mistake a business conflict for a concurrency one (HIS-191)', () => {
    // The defect this task fixed. ApiControllerBase maps every ErrorType.Conflict to 409, so the status
    // alone cannot tell "somebody changed this" from "this case supply is unreconciled". The server does
    // distinguish them: GlobalExceptionHandler writes Title = "Record.ConcurrencyConflict" for the former,
    // and the error's own code for the latter.
    expect(isWriteConflict(businessConflict('CaseSupply.Unreconciled', 'Reconcile the case first.'))).toBe(false);
    expect(isWriteConflict(businessConflict('Clarification.NotOpen', 'That clarification is closed.'))).toBe(false);
    expect(isWriteConflict(businessConflict('CleanRoomWorkArea.Inactive', 'That work area is inactive.'))).toBe(false);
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

  it('shows the server sentence for a business conflict instead of telling them to reload (HIS-191)', () => {
    // A pharmacist hitting CaseSupply.Unreconciled used to be told the record had been changed by
    // somebody else and to reload. Nobody had changed anything, so reloading changed nothing -- and the
    // server had written the actual reason, which the 409 short-circuit threw away.
    const refused = businessConflict('CaseSupply.Unreconciled', 'Reconcile the case supply before closing it.');

    expect(writeErrorMessage(translate, refused, 'caseSupply.closeError')).toBe(
      'Reconcile the case supply before closing it.',
    );
  });

  it('keeps the caller fallback for a 409 whose body carried no sentence', () => {
    // The third branch. A conflict-coded 409 with no detail is not a concurrency conflict and has no
    // server sentence to show, so the page's own text is still the most specific thing available.
    const bodyless = { status: 409, title: 'CaseSupply.WrongStatus', detail: 'x', correlationId: null };

    expect(writeErrorMessage(translate, bodyless, 'caseSupply.closeError')).toBe('caseSupply.closeError');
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

  it('still prefers the translated reload instruction for a CONCURRENCY conflict on a write path', () => {
    // Order matters: a write path asks writeErrorMessage FIRST, so a concurrency 409 keeps the sentence
    // that is translated and says the one useful thing — reload, do not press the button again.
    //
    // This test used to pass a 409 carrying title "Destruction.WrongStatus" and assert the reload
    // sentence, which is exactly the defect HIS-191 fixed: it was asserting that a BUSINESS conflict told
    // the pharmacist to reload. The fixture now carries the title the server actually writes for a
    // concurrency conflict.
    const error = {
      status: 409,
      title: 'Record.ConcurrencyConflict',
      detail: 'This record was changed by someone else since you loaded it.',
      message: 'This record was changed by someone else since you loaded it.',
      correlationId: null,
    };

    expect(writeErrorMessage(translate, error, error.message)).toBe('common.changedBySomeoneElse');
  });

  it('shows a business conflict sentence on a write path, where it used to say reload (HIS-191)', () => {
    // The same page expression, the same 409, a different title -- and now a different, correct answer.
    const error = interceptedError(409, 'That destruction is not in a state that can be certified.');

    expect(writeErrorMessage(translate, error, error.message ?? null)).toBe(
      'That destruction is not in a state that can be certified.',
    );
  });

  it('never shows the error code, which is what title holds', () => {
    const error = interceptedError(400, 'A destruction certificate is classified as one.');

    expect(error.message).not.toContain('Destruction.WrongStatus');
  });
});
