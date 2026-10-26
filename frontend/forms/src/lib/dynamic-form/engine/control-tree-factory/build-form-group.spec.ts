import { Validators } from '@angular/forms';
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

  it('applies extra sync validators from the field definition alongside required', () => {
    const withEmail: FormDefinition = {
      id: 'contact-form',
      fields: [{ key: 'email', fieldType: 'text', required: true, validators: [Validators.email] }],
    };

    const form = buildFormGroup(withEmail, { email: 'not-an-email' });

    expect(form.get('email')?.hasError('email')).toBe(true);

    form.get('email')?.setValue('real@example.com');
    expect(form.get('email')?.valid).toBe(true);
  });

  it('applies cross-field group validators from the form definition', () => {
    const matchingFields: FormDefinition = {
      id: 'password-form',
      fields: [
        { key: 'password', fieldType: 'text' },
        { key: 'confirm', fieldType: 'text' },
      ],
      groupValidators: [(group) => (group.get('password')?.value === group.get('confirm')?.value ? null : { mismatch: true })],
    };

    const form = buildFormGroup(matchingFields, { password: 'a', confirm: 'b' });
    expect(form.hasError('mismatch')).toBe(true);

    form.get('confirm')?.setValue('a');
    expect(form.hasError('mismatch')).toBe(false);
  });
});
