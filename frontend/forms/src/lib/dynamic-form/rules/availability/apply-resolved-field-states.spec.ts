import { FormControl, FormGroup } from '@angular/forms';
import type { FormDefinition } from '../../../contracts/configuration';
import type { ResolvedFieldRuleState } from '../rule-evaluation';
import { applyResolvedFieldStates } from './apply-resolved-field-states';

const DEFINITION: FormDefinition = {
  id: 'test-form',
  fields: [
    { key: 'a', fieldType: 'text' },
    { key: 'b', fieldType: 'text', required: true },
  ],
};

function buildForm(): FormGroup {
  return new FormGroup({ a: new FormControl(null), b: new FormControl(null) });
}

describe('applyResolvedFieldStates', () => {
  it('disables every control when mode is "view", regardless of rule state', () => {
    const form = buildForm();
    applyResolvedFieldStates(form, DEFINITION, 'view', new Map());

    expect(form.get('a')?.disabled).toBe(true);
    expect(form.get('b')?.disabled).toBe(true);
  });

  it('disables a field whose rule marks it hidden, even in create/edit mode', () => {
    const form = buildForm();
    const states = new Map<string, ResolvedFieldRuleState>([['a', { visible: false, required: false, disabled: false }]]);

    applyResolvedFieldStates(form, DEFINITION, 'create', states);

    expect(form.get('a')?.disabled).toBe(true);
    expect(form.get('b')?.disabled).toBe(false);
  });

  it('disables a field whose rule marks it disabled directly, without hiding it', () => {
    const form = buildForm();
    const states = new Map<string, ResolvedFieldRuleState>([['a', { visible: true, required: false, disabled: true }]]);

    applyResolvedFieldStates(form, DEFINITION, 'create', states);

    expect(form.get('a')?.disabled).toBe(true);
  });

  it('re-enables a field once nothing requires it to stay disabled', () => {
    const form = buildForm();
    form.get('a')?.disable();

    applyResolvedFieldStates(form, DEFINITION, 'create', new Map());

    expect(form.get('a')?.disabled).toBe(false);
  });

  it("adds Validators.required when a rule requires a field that isn't statically required", () => {
    const form = buildForm();
    const states = new Map<string, ResolvedFieldRuleState>([['a', { visible: true, required: true, disabled: false }]]);

    applyResolvedFieldStates(form, DEFINITION, 'create', states);

    expect(form.get('a')?.valid).toBe(false); // empty + now required
    form.get('a')?.setValue('x');
    expect(form.get('a')?.valid).toBe(true);
  });

  it('removes the rule-added required validator once the rule no longer requires it, without touching a STATICALLY required field', () => {
    const form = buildForm();
    const statesRequiring = new Map<string, ResolvedFieldRuleState>([['a', { visible: true, required: true, disabled: false }]]);
    applyResolvedFieldStates(form, DEFINITION, 'create', statesRequiring);
    expect(form.get('a')?.valid).toBe(false);

    applyResolvedFieldStates(form, DEFINITION, 'create', new Map());
    expect(form.get('a')?.valid).toBe(true); // no longer required

    // field "b" is statically required (field.required: true) -- always required regardless of rule states
    expect(form.get('b')?.valid).toBe(false);
  });
});
