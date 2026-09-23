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
 * The sentence to show when a write failed: the reload instruction for a conflict, and otherwise
 * the caller's own message, unchanged.
 *
 * Deliberately narrow. It would be easy to also surface `AppError.detail` for every other failure —
 * and today no page shows it, because they all read `error?.message` and `AppError` has no such
 * property — but that would put English server text into an Arabic UI across the whole app. That is
 * a separate problem with a separate answer; this function changes the 409 and nothing else.
 */
export function writeErrorMessage(translate: TranslateService, error: unknown, fallback: string | null): string | null {
  return isWriteConflict(error) ? translate.instant('common.changedBySomeoneElse') : fallback;
}
