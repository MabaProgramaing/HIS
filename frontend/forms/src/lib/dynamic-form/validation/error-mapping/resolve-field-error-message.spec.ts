import { FormControl, Validators } from '@angular/forms';
import type { FieldDefinition } from '../../../contracts/configuration';
import { resolveFieldErrorMessage } from './resolve-field-error-message';

const DEFINITION: FieldDefinition = { key: 'email', fieldType: 'text', label: 'Email', required: true };

describe('resolveFieldErrorMessage', () => {
  it('returns null while the control has no error', () => {
    const control = new FormControl('x');
    expect(resolveFieldErrorMessage(control, DEFINITION)).toBeNull();
  });

  it('returns null for an invalid-but-untouched-and-pristine control -- no flashing "required" before the user does anything', () => {
    const control = new FormControl(null, Validators.required);
    expect(resolveFieldErrorMessage(control, DEFINITION)).toBeNull();
  });

  it('returns the built-in message once the control is touched', () => {
    const control = new FormControl(null, Validators.required);
    control.markAsTouched();

    expect(resolveFieldErrorMessage(control, DEFINITION)).toBe('Email is required.');
  });

  it('returns the built-in message once the control is dirty, even if not touched', () => {
    const control = new FormControl(null, Validators.required);
    control.markAsDirty();

    expect(resolveFieldErrorMessage(control, DEFINITION)).toBe('Email is required.');
  });

  it("prefers the field definition's own errorMessages override for the matching key", () => {
    const definition: FieldDefinition = { ...DEFINITION, errorMessages: { required: 'Please enter your email.' } };
    const control = new FormControl(null, Validators.required);
    control.markAsTouched();

    expect(resolveFieldErrorMessage(control, definition)).toBe('Please enter your email.');
  });

  it('falls back to a generic message for an unrecognised validator key', () => {
    const control = new FormControl('bad', () => ({ customRule: true }));
    control.markAsTouched();

    expect(resolveFieldErrorMessage(control, DEFINITION)).toBe('Invalid value for Email.');
  });
});
