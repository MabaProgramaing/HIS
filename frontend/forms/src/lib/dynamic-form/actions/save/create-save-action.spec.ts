import { FormControl, FormGroup } from '@angular/forms';
import { of } from 'rxjs';
import type { FormActionContext } from '../../../contracts/action';
import type { SubmissionTransport } from '../../../contracts/submission';
import { createSaveAction } from './create-save-action';

describe('createSaveAction', () => {
  it('runs the submission pipeline using the context\'s form and value()', async () => {
    const form = new FormGroup({ name: new FormControl('Alice') });
    const transport: SubmissionTransport<{ name: string }> = { submit: jest.fn(() => of('ok')) };
    const context: FormActionContext<{ name: string }> = { form, value: () => ({ name: 'Alice' }), reset: jest.fn() };

    await createSaveAction(transport).execute(context);

    expect(transport.submit).toHaveBeenCalledWith({ name: 'Alice' });
    expect(form.pristine).toBe(true); // finalized on success, same as calling submitForm directly
  });
});
