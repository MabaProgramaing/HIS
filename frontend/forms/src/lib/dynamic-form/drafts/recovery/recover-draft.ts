import type { FormDefinition } from '../../../contracts/configuration';
import type { DraftRecord, DraftRecoveryPolicy } from '../../../contracts/draft';
import { isDraftSchemaCompatible } from '../schema-compatibility';

export type DraftRecoveryOutcome =
  | { readonly kind: 'none' }
  | { readonly kind: 'restored'; readonly value: Record<string, unknown> }
  | { readonly kind: 'needs-confirmation'; readonly draft: DraftRecord }
  | { readonly kind: 'discarded'; readonly reason: 'policy' | 'incompatible-schema' };

/**
 * A pure decision, no I/O -- loading the draft and applying `'restored'`'s value to the live form
 * are the caller's (`draft-coordinator`'s) job. `'auto'` restores only once the schema is
 * confirmed compatible; an incompatible draft is discarded outright rather than offered, since
 * applying it as-is risks writing stale/mismatched values into fields that no longer mean what
 * they used to (architecture §7.7: "invalid legacy drafts must not be silently injected").
 */
export function recoverDraft(draft: DraftRecord | null, definition: FormDefinition, policy: DraftRecoveryPolicy): DraftRecoveryOutcome {
  if (!draft) {
    return { kind: 'none' };
  }

  if (!isDraftSchemaCompatible(draft, definition)) {
    return { kind: 'discarded', reason: 'incompatible-schema' };
  }

  if (policy === 'discard') {
    return { kind: 'discarded', reason: 'policy' };
  }

  if (policy === 'prompt') {
    return { kind: 'needs-confirmation', draft };
  }

  return { kind: 'restored', value: draft.value };
}
