import type { FormArray } from '@angular/forms';
import { of } from 'rxjs';
import type { ArrayFieldDefinition } from '../../../contracts/collection';
import type { FormDefinition } from '../../../contracts/configuration';
import type { SubmissionTransport } from '../../../contracts/submission';
import { buildFormGroup } from '../../engine/control-tree-factory';
import { type ArrayFieldState, getArrayFieldState } from '../../collections/form-array';
import { submitForm } from './submit-form';

function requireArrayState(formArray: FormArray): ArrayFieldState {
  const state = getArrayFieldState(formArray);

  if (!state) {
    throw new Error('Expected a registered ArrayFieldState for this FormArray.');
  }

  return state;
}

const INVOICE_DEFINITION: FormDefinition = {
  id: 'invoice',
  fields: [
    { key: 'customer', fieldType: 'text', required: true },
    {
      kind: 'array',
      key: 'lineItems',
      itemDefinition: {
        id: 'line-item',
        fields: [
          { key: 'sku', fieldType: 'text', required: true },
          { key: 'quantity', fieldType: 'text' },
        ],
      },
    } as ArrayFieldDefinition,
  ],
};

describe('submitForm with nested array collections (Phase 4 gate)', () => {
  it('submits the correct values for every row after a reorder -- no row gets remapped to the wrong values', async () => {
    const form = buildFormGroup(INVOICE_DEFINITION, {
      customer: 'Acme',
      lineItems: [{ sku: 'A1', quantity: 1 }, { sku: 'B2', quantity: 2 }, { sku: 'C3', quantity: 3 }],
    });

    const lineItems = form.get('lineItems') as FormArray;
    const state = requireArrayState(lineItems);
    const [first] = state.items();

    state.moveItem(first.itemId, 2); // "A1" row moves to the end

    const transport: SubmissionTransport<unknown> = { submit: jest.fn(() => of('ok')) };
    const result = await submitForm(form, () => form.getRawValue(), transport);

    expect(result.success).toBe(true);
    expect(transport.submit).toHaveBeenCalledWith({
      customer: 'Acme',
      lineItems: [{ sku: 'B2', quantity: 2 }, { sku: 'C3', quantity: 3 }, { sku: 'A1', quantity: 1 }],
    });
  });

  it('submits the correct remaining rows after removing one from the middle', async () => {
    const form = buildFormGroup(INVOICE_DEFINITION, {
      customer: 'Acme',
      lineItems: [{ sku: 'A1', quantity: 1 }, { sku: 'B2', quantity: 2 }, { sku: 'C3', quantity: 3 }],
    });

    const lineItems = form.get('lineItems') as FormArray;
    const state = requireArrayState(lineItems);
    const [, middle] = state.items();
    state.removeItem(middle.itemId);

    const transport: SubmissionTransport<unknown> = { submit: jest.fn(() => of('ok')) };
    await submitForm(form, () => form.getRawValue(), transport);

    expect(transport.submit).toHaveBeenCalledWith({ customer: 'Acme', lineItems: [{ sku: 'A1', quantity: 1 }, { sku: 'C3', quantity: 3 }] });
  });

  it("a failed submission preserves the array rows exactly -- reorder isn't undone, values aren't lost", async () => {
    const form = buildFormGroup(INVOICE_DEFINITION, { customer: 'Acme', lineItems: [{ sku: 'A1' }, { sku: 'B2' }] });
    const lineItems = form.get('lineItems') as FormArray;
    const state = requireArrayState(lineItems);
    const [first] = state.items();
    state.moveItem(first.itemId, 1);

    const transport: SubmissionTransport<unknown> = { submit: () => { throw new Error('server error'); } };
    const result = await submitForm(form, () => form.getRawValue(), transport);

    expect(result.success).toBe(false);
    expect((form.getRawValue() as { lineItems: unknown[] }).lineItems).toEqual([
      { sku: 'B2', quantity: null },
      { sku: 'A1', quantity: null },
    ]);
  });

  it('a new row added before submission is included in the payload', async () => {
    const form = buildFormGroup(INVOICE_DEFINITION, { customer: 'Acme', lineItems: [{ sku: 'A1' }] });
    const lineItems = form.get('lineItems') as FormArray;
    requireArrayState(lineItems).addItem({ sku: 'NEW' });

    const transport: SubmissionTransport<unknown> = { submit: jest.fn(() => of('ok')) };
    await submitForm(form, () => form.getRawValue(), transport);

    expect(transport.submit).toHaveBeenCalledWith({
      customer: 'Acme',
      lineItems: [{ sku: 'A1', quantity: null }, { sku: 'NEW', quantity: null }],
    });
  });
});
