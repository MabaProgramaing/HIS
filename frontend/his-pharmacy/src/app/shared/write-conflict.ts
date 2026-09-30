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
/**
 * The server's own title for a concurrency conflict, and the only 409 that means the screen is stale.
 *
 * <p>
 * <b>Quoted from the server rather than guessed.</b> `GlobalExceptionHandler` builds a <em>separate</em>
 * `ProblemDetails` for `DbUpdateConcurrencyException`, and this is its `Title`:
 * `Title = "Record.ConcurrencyConflict"`. Every other 409 comes from `ApiControllerBase`, which maps any
 * `ErrorType.Conflict` to 409 and puts the business code in the same field — so `title` is exactly the
 * field that tells the two apart, and `AppError.title` already carries it (its own doc comment names this
 * value as an example).
 * </p>
 */
const CONCURRENCY_CONFLICT_TITLE = 'Record.ConcurrencyConflict';

/**
 * Whether this failure means <em>the record moved under you</em> — not merely that the server said 409.
 *
 * <p>
 * <b>Why the status alone was wrong (HIS-191).</b> This used to be `error.status === 409`, and everything
 * above is true of a concurrency conflict and of nothing else. But <b>pharmacy raises 172 conflicts that
 * are not concurrency</b> — `CaseSupply.Unreconciled`, `Clarification.NotOpen`, `CleanRoomWorkArea.Inactive`
 * and the rest — and `ApiControllerBase` maps every one of them to 409 as well. A pharmacist who hit
 * `CaseSupply.Unreconciled` was told the record had been changed by somebody else and to reload;
 * <b>reloading changes nothing</b>, because nobody changed anything.
 * </p>
 *
 * <p>
 * It survived because a subset genuinely are already-moved states — `AlreadyStopped`, `AlreadyReviewed`,
 * `AlreadyDecided` — where 'reload' is passable. It was right often enough to look right.
 * </p>
 */
export function isWriteConflict(error: unknown): boolean {
  return isAppError(error) && error.status === 409 && error.title === CONCURRENCY_CONFLICT_TITLE;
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
 * <b>Since HIS-191 the first branch is the concurrency conflict only</b>, not every 409. A business
 * conflict — 172 of them in this module — now falls through to the server's own sentence, which says what
 * was actually wrong instead of instructing a reload that would change nothing.
 * </p>
 *
 * <p>
 * <b>The concurrency 409 still does not ride on that field, for the reason the original gave:</b> the server's detail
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
