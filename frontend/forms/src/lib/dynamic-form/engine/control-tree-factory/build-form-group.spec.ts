import type { FormDefinition } from '../../../contracts/configuration';
import { buildFormGroup } from './build-form-group';

describe('buildFormGroup', () => {
  const definition: FormDefinition = {
    id: 'test-form',
    fields: [
      { key: 'name', fieldType: 'text', required: true },
      { key: 'notes', fieldType: 'text' },
    ],
  };

  it('creates one control per field, seeded from the initial value', () => {
    const form = buildFormGroup(definition, { name: 'Alice' });

    expect(form.get('name')?.value).toBe('Alice');
    expect(form.get('notes')?.value).toBeNull();
  });

  it('applies Validators.required only to fields marked required', () => {
    const form = buildFormGroup(definition);

    expect(form.get('name')?.valid).toBe(false);
    expect(form.get('notes')?.valid).toBe(true);

    form.get('name')?.setValue('Bob');
    expect(form.get('name')?.valid).toBe(true);
  });
});
