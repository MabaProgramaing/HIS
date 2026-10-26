import { signal, type Signal } from '@angular/core';
import type { FormGroup } from '@angular/forms';
import type { FieldRule } from '../../../contracts/rule';
import { evaluateFieldRules, type ResolvedFieldRuleState } from './evaluate-field-rules';

export interface FieldRuleStateTracker {
  readonly states: Signal<ReadonlyMap<string, ResolvedFieldRuleState>>;
  dispose(): void;
}

function sameStates(a: ReadonlyMap<string, ResolvedFieldRuleState>, b: ReadonlyMap<string, ResolvedFieldRuleState>): boolean {
  if (a.size !== b.size) {
    return false;
  }

  for (const [key, state] of a) {
    const other = b.get(key);

    if (!other || other.visible !== state.visible || other.required !== state.required || other.disabled !== state.disabled) {
      return false;
    }
  }

  return true;
}

/**
 * Recomputes every rule's resolved state whenever the form's raw values change -- the one place
 * both the engine (for rendering/disabling fields) and `FormService` (for the active submission
 * payload) read a form's current rule-driven field states from, so the two never disagree.
 *
 * Uses a content-aware `equal` so a recompute that lands on the SAME resolved states (e.g. the
 * `applyResolvedFieldStates` pass that's itself triggered by a prior pass's `disable()` calls,
 * confirming nothing further needs to change) doesn't notify downstream signals/effects at all --
 * `evaluateFieldRules` always returns a brand-new `Map` object, which the default `Object.is`
 * signal equality would treat as "changed" forever, creating an endless (and in testing, an
 * actually-hanging) re-evaluate loop even though no real value is ever different.
 */
export function trackFieldRuleStates(form: FormGroup, rules: readonly FieldRule[]): FieldRuleStateTracker {
  const states = signal(evaluateFieldRules(rules, form.getRawValue()), { equal: sameStates });
  const subscription = form.valueChanges.subscribe(() => states.set(evaluateFieldRules(rules, form.getRawValue())));

  return {
    states: states.asReadonly(),
    dispose: () => subscription.unsubscribe(),
  };
}
