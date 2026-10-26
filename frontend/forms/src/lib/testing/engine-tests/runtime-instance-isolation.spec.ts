import { TestBed } from '@angular/core/testing';
import type { FormDefinition } from '../../contracts/configuration';
import type { DraftIdentity } from '../../contracts/draft';
import type { FieldRule } from '../../contracts/rule';
import { createInMemoryDraftStorage } from '../../dynamic-form/drafts';
import { FormService } from '../../public-api';

const DEFINITION: FormDefinition = {
  id: 'contact',
  fields: [
    { key: 'country', fieldType: 'text' },
    { key: 'state', fieldType: 'text' },
  ],
};

const STATE_VISIBLE_WHEN_US: FieldRule = { targetKey: 'state', dependsOn: ['country'], effect: 'visible', evaluate: (v) => v['country'] === 'US' };

/**
 * Architecture §7.8: "Multiple forms can coexist. Each has its own configuration snapshot,
 * control tree, runtime state, drafts, subscriptions ... nothing here is shared mutable module
 * state." Three instances of the SAME definition, each with its own mode/rules/draft, all open at
 * once -- none of them should see another's state.
 */
describe('runtime instance isolation across mode, rules, and drafts', () => {
  it('keeps mode, rule-driven visibility, and draft storage completely separate per instance', () => {
    const service = TestBed.inject(FormService);
    const storage = createInMemoryDraftStorage();

    const instanceA = service.open({ definition: DEFINITION, mode: 'view', rules: [STATE_VISIBLE_WHEN_US] });
    const instanceB = service.open({
      definition: DEFINITION,
      mode: 'create',
      rules: [STATE_VISIBLE_WHEN_US],
      draft: { identity: identityFor('instance-b'), storage },
    });
    const instanceC = service.open({ definition: DEFINITION, mode: 'edit' });

    // Mode is per-instance.
    expect(instanceA.mode()).toBe('view');
    expect(instanceB.mode()).toBe('create');
    expect(instanceC.mode()).toBe('edit');

    instanceB.setMode('view');
    expect(instanceA.mode()).toBe('view'); // unaffected by B's own switch
    expect(instanceC.mode()).toBe('edit');

    // Rule-driven visibility/values are per-instance -- editing B's form never touches A's.
    instanceB.form.get('country')?.setValue('US');
    expect(instanceA.form.get('country')?.value).toBeNull();
    expect(instanceB.form.get('state')?.disabled).toBe(true); // B is in view mode now, regardless of visibility

    // Only B was given a draft config -- A and C stay inert.
    expect(instanceA.draftRecovery()).toBeNull();
    expect(instanceC.draftRecovery()).toBeNull();

    instanceA.close();
    instanceB.close();
    instanceC.close();
  });

  it('gives every instance its own FormGroup -- never the same object, even for identical config', () => {
    const service = TestBed.inject(FormService);
    const instances = Array.from({ length: 5 }, () => service.open({ definition: DEFINITION }));
    const uniqueForms = new Set(instances.map((instance) => instance.form));

    expect(uniqueForms.size).toBe(5);
    instances.forEach((instance) => instance.close());
  });
});

function identityFor(instanceKey: string): DraftIdentity {
  return { userId: 'u1', formId: 'contact', mode: 'create', recordId: null, instanceKey };
}
