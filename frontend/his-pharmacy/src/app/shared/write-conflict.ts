import { isAppError } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';

/**
 * The client half of the §51 concurrency contract (HIS-128).
 *
 * The server has held up its end since before this task: `GlobalExceptionHandler` turns a
 * `DbUpdateConcurrencyException` into a **409** whose detail says the record was changed by
 * somebody else. What was missing is the app honouring it. A 409 is not an ordinary failure — the
 * write was *refused*, the screen is showing stale data, and the only useful instruction is to
 * reload. A page that reports "could not save" invites the pharmacist to press the button again,
 * which is exactly the wrong thing to do.
 *
 * The sentence is translated here rather than passed through from the server, because the server's
 * detail is English and this app runs in Arabic too.
 */
export function isWriteConflict(error: unknown): boolean {
  return isAppError(error) && error.status === 409;
}

/**
 * The sentence to show when a write failed: the reload instruction for a conflict, the server's own
 * sentence for anything else it wrote one for, and the caller's fallback when it did not.
 *
 * <p>
 * <b>The middle case is new (HIS-171) and it is why this function is now worth calling on every write.</b>
 * `AppError` gained a `message` carrying the response body's `detail`, so the original comment here —
 * "today no page shows it, because they all read `error?.message` and `AppError` has no such property" —
 * is no longer true. Preferring it over the caller's fallback is one line in one place, and it sweeps the
 * fourteen sites that call this helper without editing any of them.
 * </p>
 *
 * <p>
 * <b>The 409 still does not ride on that field, for the reason the original gave:</b> the server's detail
 * is <b>English</b> and this app runs in Arabic too. A conflict is the one failure whose sentence is
 * always the same and therefore worth translating locally — <em>reload, do not press again</em>. For every
 * other failure an informative English sentence beats a generic local one, which is the trade HIS-171 made
 * deliberately; a general answer needs the server to localise, or an error-code-to-key map, and that is a
 * task rather than a line.
 * </p>
 *
 * <p>
 * The fallback survives when the server sent no sentence, which is the whole reason `AppError.message` is
 * optional: the page's own text is more specific than any generic filler a shared layer could invent.
 * </p>
 */
export function writeErrorMessage(translate: TranslateService, error: unknown, fallback: string | null): string | null {
  if (isWriteConflict(error)) {
    return translate.instant('common.changedBySomeoneElse');
  }

  return (isAppError(error) ? error.message : null) ?? fallback;
}
