/**
 * Shared single-leaf-condition editor model for `WorkflowStepDefinition.ConditionJson` and
 * `BusinessRuleDefinition.ConditionJson` -- both are evaluated by the same backend
 * `RuleConditionEvaluator` and accept the same leaf shape `{ field, operator, value }` (or a nested
 * `{ op, conditions }` group, which this v1 UI deliberately does not expose -- see the phase brief).
 */
export const CONDITION_OPERATORS = [
  'Equals',
  'NotEquals',
  'GreaterThan',
  'GreaterThanOrEqual',
  'LessThan',
  'LessThanOrEqual',
  'Contains',
  'In',
] as const;

export interface ConditionFormValue {
  field: string;
  operator: string;
  value: string;
}

export function emptyConditionForm(): ConditionFormValue {
  return { field: '', operator: 'Equals', value: '' };
}

/** An empty AND-group is vacuously true (see RuleConditionEvaluator.EvaluateNode) -- the honest
 * "always applies" condition to send where the backend requires a non-empty ConditionJson but the
 * admin left the condition fields blank (BusinessRuleDefinition; WorkflowStepDefinition just accepts null instead). */
export const ALWAYS_TRUE_CONDITION_JSON = JSON.stringify({ op: 'AND', conditions: [] });

function parseScalar(raw: string): string | number {
  const trimmed = raw.trim();
  const asNumber = Number(trimmed);
  return trimmed !== '' && !Number.isNaN(asNumber) ? asNumber : trimmed;
}

/** Returns null when the field is left blank -- caller decides what "no condition" means for its endpoint. */
export function buildConditionJson(form: ConditionFormValue): string | null {
  if (!form.field.trim() || !form.operator) {
    return null;
  }

  const value =
    form.operator === 'In'
      ? form.value
          .split(',')
          .map((part) => part.trim())
          .filter((part) => part !== '')
          .map(parseScalar)
      : parseScalar(form.value);

  return JSON.stringify({ field: form.field.trim(), operator: form.operator, value });
}

export function parseConditionJson(json: string | null): ConditionFormValue {
  if (!json) {
    return emptyConditionForm();
  }

  try {
    const parsed = JSON.parse(json) as { field?: unknown; operator?: unknown; value?: unknown };

    if (parsed && typeof parsed === 'object' && 'field' in parsed) {
      return {
        field: String(parsed.field ?? ''),
        operator: String(parsed.operator ?? 'Equals'),
        value: Array.isArray(parsed.value) ? parsed.value.join(', ') : String(parsed.value ?? ''),
      };
    }
  } catch {
    // Malformed or a nested op/conditions group -- neither is editable by this single-leaf form.
  }

  return emptyConditionForm();
}
