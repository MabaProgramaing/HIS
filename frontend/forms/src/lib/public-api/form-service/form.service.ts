import { Injectable, signal } from '@angular/core';
import type { FormDefinition } from '../../contracts/configuration';
import type { FormMode } from '../../contracts/state';
import { buildFormGroup } from '../../dynamic-form/engine/control-tree-factory';
import { applyFormMode } from '../../dynamic-form/modes';
import { trackFormInstanceState } from '../../dynamic-form/state/form-state';
import type { FormInstanceHandle } from '../form-instance-handle';

export interface OpenFormConfig<TValue extends Record<string, unknown> = Record<string, unknown>> {
  readonly definition: FormDefinition;
  readonly mode?: FormMode;
  readonly initialValue?: Partial<TValue>;
}

let nextInstanceId = 0;

/**
 * Opens a form instance: builds its control tree and hands back an isolated handle. This service
 * owns instance lifecycle only, not UI -- the caller binds the handle's `form` to a
 * `<pf-dynamic-form>` inside whichever `<pf-presentation-host>` it wants.
 */
@Injectable({ providedIn: 'root' })
export class FormService {
  open<TValue extends Record<string, unknown> = Record<string, unknown>>(config: OpenFormConfig<TValue>): FormInstanceHandle<TValue> {
    const id = `form-instance-${nextInstanceId++}`;
    const form = buildFormGroup(config.definition, config.initialValue ?? {});
    const mode = signal<FormMode>(config.mode ?? 'create');
    const state = trackFormInstanceState(form);

    applyFormMode(form, mode());

    return {
      id,
      form,
      mode: mode.asReadonly(),
      valid: state.valid,
      dirty: state.dirty,
      setMode: (next) => {
        mode.set(next);
        applyFormMode(form, next);
      },
      value: () => form.getRawValue() as TValue,
      reset: (value) => form.reset(value ?? {}),
      close: () => state.dispose(),
    };
  }
}
