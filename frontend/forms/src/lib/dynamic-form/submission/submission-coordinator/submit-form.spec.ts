import { FormControl, FormGroup, Validators } from '@angular/forms';
import { of, throwError } from 'rxjs';
import type { SubmissionTransport } from '../../../contracts/submission';
import { submitForm } from './submit-form';

function buildForm(): FormGroup {
  return new FormGroup({ name: new FormControl('', Validators.required) });
}

describe('submitForm', () => {
  it('submits the built payload through the transport and reports success', async () => {
    const form = buildForm();
    form.get('name')?.setValue('Alice');
    const transport: SubmissionTransport<{ name: string }, { id: string }> = { submit: jest.fn(() => of({ id: 'srv-1' })) };

    const result = await submitForm(form, () => ({ name: form.get('name')?.value }), transport);

    expect(result).toEqual({ success: true, response: { id: 'srv-1' } });
    expect(transport.submit).toHaveBeenCalledWith({ name: 'Alice' });
  });

  it('accepts a transport that returns a Promise instead of an Observable', async () => {
    const form = buildForm();
    form.get('name')?.setValue('Alice');
    const transport: SubmissionTransport<{ name: string }> = { submit: () => Promise.resolve('ok') };

    const result = await submitForm(form, () => ({ name: form.get('name')?.value }), transport);

    expect(result).toEqual({ success: true, response: 'ok' });
  });

  it('marks the form pristine on confirmed success (post-submit finalization)', async () => {
    const form = buildForm();
    form.get('name')?.setValue('Alice');
    form.get('name')?.markAsDirty(); // setValue() alone never dirties a control -- see the Phase 3 lesson in memory
    expect(form.dirty).toBe(true);

    await submitForm(form, () => ({ name: form.get('name')?.value }), { submit: () => of('ok') });

    expect(form.pristine).toBe(true);
  });

  it('never calls the transport for an invalid form, and touches every control so its error shows', async () => {
    const form = buildForm(); // name is empty + required
    const transport: SubmissionTransport<{ name: string }> = { submit: jest.fn() };

    const result = await submitForm(form, () => ({ name: form.get('name')?.value }), transport);

    expect(result).toEqual({ success: false, error: 'validation' });
    expect(transport.submit).not.toHaveBeenCalled();
    expect(form.get('name')?.touched).toBe(true);
  });

  it("GATE: a failed submission preserves the form's state exactly -- values and dirty stay, pristine is never set", async () => {
    const form = buildForm();
    form.get('name')?.setValue('Alice');
    form.get('name')?.markAsDirty();
    const transport: SubmissionTransport<{ name: string }> = { submit: () => throwError(() => new Error('network down')) };

    const result = await submitForm(form, () => ({ name: form.get('name')?.value }), transport);

    expect(result.success).toBe(false);
    expect((result.error as Error).message).toBe('network down');
    expect(form.get('name')?.value).toBe('Alice'); // untouched
    expect(form.dirty).toBe(true); // never finalized
    expect(form.pristine).toBe(false);
  });

  it('a rejecting Promise-based transport is handled the same way as a throwing Observable', async () => {
    const form = buildForm();
    form.get('name')?.setValue('Alice');
    form.get('name')?.markAsDirty();
    const transport: SubmissionTransport<{ name: string }> = { submit: () => Promise.reject(new Error('boom')) };

    const result = await submitForm(form, () => ({ name: form.get('name')?.value }), transport);

    expect(result.success).toBe(false);
    expect(form.dirty).toBe(true);
  });
});
