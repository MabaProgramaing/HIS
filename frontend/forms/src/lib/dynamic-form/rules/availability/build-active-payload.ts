import type { ResolvedFieldRuleState } from '../rule-evaluation';

/**
 * Hidden values stay in the `FormGroup` (so they're never lost -- `disable()` never clears a
 * value) but are excluded from what actually gets submitted: architecture §7.2's "Retain &
 * Exclude" default. Deliberately its own explicit filter rather than relying on Angular's
 * disabled-value-filtering (`form.value` vs `getRawValue()`) -- a field can be disabled for an
 * unrelated reason (view mode, a rule's own `disabled` effect) without being hidden, and that
 * value must still be included (architecture risk register: "do not rely only on Angular
 * disabled state").
 */
export function buildActivePayload(
  rawValue: Readonly<Record<string, unknown>>,
  ruleStates: ReadonlyMap<string, ResolvedFieldRuleState>,
): Record<string, unknown> {
  const active: Record<string, unknown> = { ...rawValue };

  for (const [key, state] of ruleStates) {
    if (state.visible === false) {
      delete active[key];
    }
  }

  return active;
}
