import { TestBed } from '@angular/core/testing';
import type { FormDefinition } from '../../contracts/configuration';
import type { DraftIdentity } from '../../contracts/draft';
import type { FieldRule } from '../../contracts/rule';
import { createInMemoryDraftStorage } from '../../dynamic-form/drafts';
import { FormService } from './form.service';

const DEFINITION: FormDefinition = {
  id: 'contact-form',
  fields: [
    { key: 'name', fieldType: 'text', required: true },
    { key: 'notes', fieldType: 'text' },
  ],
};

const ADDRESS_DEFINITION: FormDefinition = {
  id: 'address-form',
  fields: [
    { key: 'country', fieldType: 'text' },
    { key: 'state', fieldType: 'text' },
  ],
};

const STATE_VISIBLE_WHEN_US: FieldRule = {
  targetKey: 'state',
  dependsOn: ['country'],
  effect: 'visible',
  evaluate: (v) => v['country'] === 'US',
};

describe('FormService', () => {
  let service: FormService;

  beforeEach(() => {
    service = TestBed.inject(FormService);
  });

  it('opens an instance with a control tree matching the definition, seeded from the initial value', () => {
    const handle = service.open({ definition: DEFINITION, initialValue: { name: 'Alice' } });

    expect(handle.form.get('name')?.value).toBe('Alice');
    expect(handle.value()).toEqual({ name: 'Alice', notes: null });
  });

  it('gives each open instance its own isolated id and control tree', () => {
    const first = service.open({ definition: DEFINITION });
    const second = service.open({ definition: DEFINITION });

    expect(first.id).not.toBe(second.id);
    expect(first.form).not.toBe(second.form);

    first.form.get('name')?.setValue('Only first');
    expect(second.form.get('name')?.value).toBeNull();
  });

  it('defaults to create mode (writable) and switches to view (disabled) via setMode', () => {
    const handle = service.open({ definition: DEFINITION });

    expect(handle.mode()).toBe('create');
    expect(handle.form.disabled).toBe(false);

    handle.setMode('view');

    expect(handle.mode()).toBe('view');
    expect(handle.form.disabled).toBe(true);
  });

  it('opens directly in view mode when the config says so', () => {
    const handle = service.open({ definition: DEFINITION, mode: 'view' });

    expect(handle.form.disabled).toBe(true);
  });

  it('tracks validity as the form changes', () => {
    const handle = service.open({ definition: DEFINITION });

    expect(handle.valid()).toBe(false); // name is required and empty

    handle.form.get('name')?.setValue('Alice');

    expect(handle.valid()).toBe(true);
  });

  it('tracks dirty once a field is actually edited -- setValue() alone never dirties a control, matching Angular\'s own pristine/dirty semantics (a real edit, bridged by DynamicFieldHostComponent, calls markAsDirty() before setValue())', () => {
    const handle = service.open({ definition: DEFINITION });

    handle.form.get('name')?.setValue('Alice');
    expect(handle.dirty()).toBe(false);

    handle.form.get('name')?.markAsDirty();
    handle.form.get('name')?.setValue('Bob');
    expect(handle.dirty()).toBe(true);
  });

  it('reset() restores the given value and clears dirty', () => {
    const handle = service.open({ definition: DEFINITION });
    handle.form.get('name')?.setValue('Alice');

    handle.reset({ name: null, notes: null });

    expect(handle.form.get('name')?.value).toBeNull();
    expect(handle.dirty()).toBe(false);
  });

  it('close() stops the instance from tracking further form changes', () => {
    const handle = service.open({ definition: DEFINITION });
    handle.close();

    handle.form.get('name')?.setValue('Alice');

    expect(handle.dirty()).toBe(false); // stale on purpose -- the subscription was released
  });

  it("Retain & Exclude: a hidden field's value stays on the control but drops out of the active payload, and comes back once visible again", () => {
    const handle = service.open({ definition: ADDRESS_DEFINITION, rules: [STATE_VISIBLE_WHEN_US] });

    handle.form.get('state')?.setValue('TX');
    handle.form.get('country')?.setValue('CA'); // state is now hidden (and disabled as a result)

    expect(handle.form.get('state')?.disabled).toBe(true);
    expect(handle.form.get('state')?.value).toBe('TX'); // retained
    expect(handle.value()['state']).toBeUndefined(); // excluded from the payload while hidden
    expect(handle.value()['country']).toBe('CA');

    handle.form.get('country')?.setValue('US'); // state becomes visible again

    expect(handle.form.get('state')?.disabled).toBe(false);
    expect(handle.value()['state']).toBe('TX'); // included again, unchanged
  });

  it("a hidden field's own `required: true` never blocks the FormGroup's overall validity while it's hidden", () => {
    const definitionWithRequiredState: FormDefinition = {
      ...ADDRESS_DEFINITION,
      fields: ADDRESS_DEFINITION.fields.map((field) => (field.key === 'state' ? { ...field, required: true } : field)),
    };
    const handle = service.open({ definition: definitionWithRequiredState, rules: [STATE_VISIBLE_WHEN_US] });

    handle.form.get('country')?.setValue('CA'); // state stays hidden -- empty AND required, but disabled

    expect(handle.form.get('state')?.disabled).toBe(true);
    expect(handle.valid()).toBe(true);

    handle.form.get('country')?.setValue('US'); // visible again, still empty -- now it DOES block

    expect(handle.valid()).toBe(false);
  });

  it('without a draft config, the draft-related handle members stay inert', () => {
    const handle = service.open({ definition: DEFINITION });

    expect(handle.draftRecovery()).toBeNull();
    expect(handle.draftSaveStatus()).toBe('idle');
    expect(() => handle.applyRecoveredDraft()).not.toThrow();
    expect(() => handle.discardDraft()).not.toThrow();
  });

  it('with a draft config, autosaves and restores across a close/reopen (same GATE as createDraftCoordinator, through the public API)', () => {
    jest.useFakeTimers();
    const storage = createInMemoryDraftStorage();
    const identity: DraftIdentity = { userId: 'u1', formId: 'contact-form', mode: 'create', recordId: null };

    const first = service.open({ definition: DEFINITION, draft: { identity, storage } });
    first.form.get('name')?.setValue('Alice');
    jest.advanceTimersByTime(1000);
    first.close();

    const second = service.open({ definition: DEFINITION, draft: { identity, storage } });

    expect(second.draftRecovery()).toEqual({ kind: 'restored', value: { name: 'Alice', notes: null } });
    expect(second.form.get('name')?.value).toBe('Alice');

    second.discardDraft();
    jest.useRealTimers();
  });
});
