import type { FormMode } from '../state';

/**
 * What scopes one draft to exactly the right form instance and nobody else's. Two different
 * unsaved Create instances of the same form must never overwrite each other -- scope by `userId`
 * (or tenant) AND a caller-supplied `instanceKey` when more than one Create draft of the same form
 * can coexist (e.g. two browser tabs); leave `instanceKey` out for the common case of "one draft
 * per form+record" (architecture §7.7).
 */
export interface DraftIdentity {
  readonly userId: string;
  readonly formId: string;
  readonly mode: FormMode;
  /** The record being edited, when `mode !== 'create'`. `null` for a fresh Create draft. */
  readonly recordId: string | null;
  readonly instanceKey?: string;
}
