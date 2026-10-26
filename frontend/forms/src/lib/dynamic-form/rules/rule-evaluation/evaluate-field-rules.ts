import type { FieldRule } from '../../../contracts/rule';

export interface ResolvedFieldRuleState {
  readonly visible: boolean;
  readonly required: boolean;
  readonly disabled: boolean;
}

const DEFAULT_STATE: ResolvedFieldRuleState = { visible: true, required: false, disabled: false };

/** Folds every rule targeting each field into one resolved state. A field with no rules at all gets the default (visible, not forced required/disabled). */
export function evaluateFieldRules(rules: readonly FieldRule[], values: Readonly<Record<string, unknown>>): ReadonlyMap<string, ResolvedFieldRuleState> {
  const resolved = new Map<string, ResolvedFieldRuleState>();

  for (const rule of rules) {
    const current = resolved.get(rule.targetKey) ?? DEFAULT_STATE;
    resolved.set(rule.targetKey, { ...current, [rule.effect]: rule.evaluate(values) });
  }

  return resolved;
}
