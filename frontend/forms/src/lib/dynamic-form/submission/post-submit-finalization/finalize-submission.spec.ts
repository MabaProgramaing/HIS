import { FormControl, FormGroup } from '@angular/forms';
import { finalizeSubmission } from './finalize-submission';

describe('finalizeSubmission', () => {
  it('marks the form (and its controls) pristine', () => {
    const form = new FormGroup({ name: new FormControl('Alice') });
    form.get('name')?.markAsDirty();

    finalizeSubmission(form);

    expect(form.pristine).toBe(true);
    expect(form.get('name')?.pristine).toBe(true);
  });
});
