export type FieldRuleEffect = 'visible' | 'required' | 'disabled';

/**
 * Evaluates one effect (visibility/required/disabled) for `targetKey` from the form's current raw
 * values. `dependsOn` is declared explicitly so cycles can be detected before a form ever renders
 * (see `dependency-tracking`) -- it does not itself narrow when `evaluate` runs.
 */
export interface FieldRule {
  readonly targetKey: string;
  readonly dependsOn: readonly string[];
  readonly effect: FieldRuleEffect;
  evaluate(values: Readonly<Record<string, unknown>>): boolean;
}
