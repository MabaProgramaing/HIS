import { TestBed } from '@angular/core/testing';
import type { FormDefinition } from '../../contracts/configuration';
import { FormService } from './form.service';

const DEFINITION: FormDefinition = {
  id: 'contact-form',
  fields: [
    { key: 'name', fieldType: 'text', required: true },
    { key: 'notes', fieldType: 'text' },
  ],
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
});
