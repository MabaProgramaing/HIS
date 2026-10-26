import { FormControl, FormGroup, Validators } from '@angular/forms';
import { isFormSubmittable } from './is-form-submittable';

describe('isFormSubmittable', () => {
  it('returns false and touches every control for an invalid form', () => {
    const form = new FormGroup({ name: new FormControl('', Validators.required) });

    expect(isFormSubmittable(form)).toBe(false);
    expect(form.get('name')?.touched).toBe(true);
  });

  it('returns true for a valid form', () => {
    const form = new FormGroup({ name: new FormControl('Alice', Validators.required) });
    expect(isFormSubmittable(form)).toBe(true);
  });
});
