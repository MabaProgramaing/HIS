import type { FormGroup } from '@angular/forms';
import { Validators } from '@angular/forms';
import type { FormDefinition } from '../../../contracts/configuration';
import type { FormMode } from '../../../contracts/state';
import type { ResolvedFieldRuleState } from '../rule-evaluation';

/**
 * Combines mode + rule-resolved disabled/required/visible into each field's actual control
 * state. A hidden field is always disabled too, regardless of its own rule's `disabled` effect --
 * that's what excludes it from the `FormGroup`'s overall validity (architecture §7.2: "Hidden
 * controls must not block submission validation"). The value itself is untouched either way
 * (disable() never clears a control's value), and excluding a hidden field from the *submission
 * payload* is a SEPARATE, explicit step -- see `buildActivePayload` -- not something this
 * function or Angular's own disabled-state does implicitly.
 */
export function applyResolvedFieldStates(
  form: FormGroup,
  definition: FormDefinition,
  mode: FormMode,
  ruleStates: ReadonlyMap<string, ResolvedFieldRuleState>,
): void {
  for (const field of definition.fields) {
    const control = form.get(field.key);

    if (!control) {
      continue;
    }

    const state = ruleStates.get(field.key);
    const hidden = state?.visible === false;
    const effectiveDisabled = mode === 'view' || !!state?.disabled || hidden;

    if (effectiveDisabled && control.enabled) {
      control.disable();
    } else if (!effectiveDisabled && control.disabled) {
      control.enable();
    }

    const requiresValidator = field.required || !!state?.required;
    const hasRequiredValidator = control.hasValidator(Validators.required);

    if (requiresValidator && !hasRequiredValidator) {
      control.addValidators(Validators.required);
      control.updateValueAndValidity();
    } else if (!requiresValidator && hasRequiredValidator) {
      control.removeValidators(Validators.required);
      control.updateValueAndValidity();
    }
  }
}
