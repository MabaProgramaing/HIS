import type { FormArray } from '@angular/forms';
import { of } from 'rxjs';
import type { ArrayFieldDefinition } from '../../contracts/collection';
import type { FormDefinition } from '../../contracts/configuration';
import type { FieldRule } from '../../contracts/rule';
import type { SubmissionTransport } from '../../contracts/submission';
import { type ArrayFieldState, getArrayFieldState } from '../../dynamic-form/collections/form-array';

function requireArrayState(formArray: FormArray): ArrayFieldState {
  const state = getArrayFieldState(formArray);

  if (!state) {
    throw new Error('Expected a registered ArrayFieldState for this FormArray.');
  }

  return state;
}
import { buildFormGroup } from '../../dynamic-form/engine/control-tree-factory';
import { applyResolvedFieldStates, buildActivePayload, evaluateFieldRules } from '../../dynamic-form/rules';
import { submitForm } from '../../dynamic-form/submission';

/**
 * A full, realistic form: a hidden-by-rule field, a repeatable row collection, and a real
 * submission -- every phase's own piece composing together, not just in isolation. This is the
 * kind of form the whole framework exists to support.
 */
const PURCHASE_ORDER_DEFINITION: FormDefinition = {
  id: 'purchase-order',
  fields: [
    { key: 'supplier', fieldType: 'text', required: true },
    { key: 'country', fieldType: 'text' },
    { key: 'taxId', fieldType: 'text', required: true }, // only relevant (and required) for a foreign supplier
    {
      kind: 'array',
      key: 'lines',
      itemDefinition: {
        id: 'po-line',
        fields: [
          { key: 'sku', fieldType: 'text', required: true },
          { key: 'quantity', fieldType: 'text' },
        ],
      },
    } as ArrayFieldDefinition,
  ],
};

const TAX_ID_RULES: FieldRule[] = [
  { targetKey: 'taxId', dependsOn: ['country'], effect: 'visible', evaluate: (v) => v['country'] !== 'US' },
];

describe('full pipeline: rules + collections + submission composed together', () => {
  it('a domestic order never requires/sends taxId, and submits its line items in the order they end up in after editing', async () => {
    const form = buildFormGroup(PURCHASE_ORDER_DEFINITION, {
      supplier: 'Acme',
      country: 'US',
      lines: [{ sku: 'A1', quantity: 1 }, { sku: 'B2', quantity: 2 }],
    });

    const ruleStates = evaluateFieldRules(TAX_ID_RULES, form.getRawValue());
    applyResolvedFieldStates(form, PURCHASE_ORDER_DEFINITION, 'create', ruleStates);

    expect(form.get('taxId')?.disabled).toBe(true); // hidden for a US supplier
    expect(form.valid).toBe(true); // taxId's own `required` never blocks this, because it's hidden

    // Add a third line, then reorder -- the active payload must reflect the FINAL state exactly.
    const lines = requireArrayState(form.get('lines') as FormArray);
    lines.addItem({ sku: 'C3', quantity: 3 });
    const [first] = lines.items();
    lines.moveItem(first.itemId, 2);

    const transport: SubmissionTransport<unknown> = { submit: jest.fn(() => of({ id: 'po-123' })) };
    const result = await submitForm(form, () => buildActivePayload(form.getRawValue(), ruleStates), transport);

    expect(result).toEqual({ success: true, response: { id: 'po-123' } });
    expect(transport.submit).toHaveBeenCalledWith({
      supplier: 'Acme',
      country: 'US',
      // taxId excluded -- hidden for this supplier
      lines: [{ sku: 'B2', quantity: 2 }, { sku: 'C3', quantity: 3 }, { sku: 'A1', quantity: 1 }],
    });
  });

  it('a foreign order requires taxId, and a failed submission preserves every edit (rule state, line order, values)', async () => {
    const form = buildFormGroup(PURCHASE_ORDER_DEFINITION, {
      supplier: 'Globex',
      country: 'DE',
      lines: [{ sku: 'X1' }],
    });

    const ruleStates = evaluateFieldRules(TAX_ID_RULES, form.getRawValue());
    applyResolvedFieldStates(form, PURCHASE_ORDER_DEFINITION, 'create', ruleStates);

    expect(form.get('taxId')?.disabled).toBe(false); // visible for a foreign supplier
    expect(form.valid).toBe(false); // ...and therefore its `required` DOES block submission while empty

    const lines = requireArrayState(form.get('lines') as FormArray);
    lines.addItem({ sku: 'X2' });

    const transport: SubmissionTransport<unknown> = { submit: jest.fn() };
    const result = await submitForm(form, () => buildActivePayload(form.getRawValue(), ruleStates), transport);

    expect(result).toEqual({ success: false, error: 'validation' });
    expect(transport.submit).not.toHaveBeenCalled();
    // Nothing was reset or lost -- the line the user added is still exactly there.
    expect((form.getRawValue() as { lines: unknown[] }).lines).toEqual([{ sku: 'X1', quantity: null }, { sku: 'X2', quantity: null }]);

    // Now the user fills in the missing taxId and retries -- same form, same instance.
    form.get('taxId')?.setValue('DE123456789');
    const retry = await submitForm(form, () => buildActivePayload(form.getRawValue(), ruleStates), { submit: () => of('ok') });

    expect(retry.success).toBe(true);
  });
});
