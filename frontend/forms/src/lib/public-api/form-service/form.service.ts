import { Injectable, signal } from '@angular/core';
import type { FormDefinition } from '../../contracts/configuration';
import type { FieldRule, FieldValueReaction } from '../../contracts/rule';
import type { FormMode } from '../../contracts/state';
import { buildFormGroup } from '../../dynamic-form/engine/control-tree-factory';
import { applyResolvedFieldStates, applyValueReactions, buildActivePayload, detectRuleCycles, trackFieldRuleStates } from '../../dynamic-form/rules';
import { trackFormInstanceState } from '../../dynamic-form/state/form-state';
import type { FormInstanceHandle } from '../form-instance-handle';

export interface OpenFormConfig<TValue extends Record<string, unknown> = Record<string, unknown>> {
  readonly definition: FormDefinition;
  readonly mode?: FormMode;
  readonly initialValue?: Partial<TValue>;
  readonly rules?: readonly FieldRule[];
  readonly valueReactions?: readonly FieldValueReaction[];
}

let nextInstanceId = 0;

/**
 * Opens a form instance: builds its control tree and hands back an isolated handle. This service
 * owns instance lifecycle only, not UI -- the caller binds the handle's `form` to a
 * `<pf-dynamic-form>` inside whichever `<pf-presentation-host>` it wants (pass the SAME
 * `rules`/`valueReactions` there too, so rendering and this handle's own active-payload filtering
 * agree on what's hidden).
 */
@Injectable({ providedIn: 'root' })
export class FormService {
  open<TValue extends Record<string, unknown> = Record<string, unknown>>(config: OpenFormConfig<TValue>): FormInstanceHandle<TValue> {
    const id = `form-instance-${nextInstanceId++}`;
    const rules = config.rules ?? [];

    detectRuleCycles(rules);

    const form = buildFormGroup(config.definition, config.initialValue ?? {});
    const mode = signal<FormMode>(config.mode ?? 'create');
    const state = trackFormInstanceState(form);
    const ruleTracker = trackFieldRuleStates(form, rules);
    const reactionSubscriptions = applyValueReactions(form, config.valueReactions ?? []);

    // `applyResolvedFieldStates` already folds `mode` into each control's disabled state -- no
    // separate `applyFormMode` call needed (a FormGroup's own `.disabled` getter is already true
    // once every one of its children is disabled, so nothing extra needs disabling at this level).
    const applyFieldStates = () => applyResolvedFieldStates(form, config.definition, mode(), ruleTracker.states());

    applyFieldStates();
    const applySubscription = form.valueChanges.subscribe(applyFieldStates);

    return {
      id,
      form,
      mode: mode.asReadonly(),
      valid: state.valid,
      dirty: state.dirty,
      setMode: (next) => {
        mode.set(next);
        applyFieldStates();
      },
      value: () => buildActivePayload(form.getRawValue(), ruleTracker.states()) as TValue,
      reset: (value) => form.reset(value ?? {}),
      close: () => {
        state.dispose();
        ruleTracker.dispose();
        applySubscription.unsubscribe();
        reactionSubscriptions.forEach((subscription) => subscription.unsubscribe());
      },
    };
  }
}
