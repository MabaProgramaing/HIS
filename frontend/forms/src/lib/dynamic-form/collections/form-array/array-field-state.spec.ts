import { FormControl, FormGroup } from '@angular/forms';
import type { ArrayFieldDefinition } from '../../../contracts/collection';
import type { FormDefinition } from '../../../contracts/configuration';
import { createArrayFieldState } from './array-field-state';

const ROW_DEFINITION: FormDefinition = {
  id: 'line-item',
  fields: [
    { key: 'sku', fieldType: 'text' },
    { key: 'quantity', fieldType: 'text' },
  ],
};

const ARRAY_DEFINITION: ArrayFieldDefinition = {
  kind: 'array',
  key: 'lineItems',
  itemDefinition: ROW_DEFINITION,
};

function buildRowGroup(_definition: FormDefinition, initialValue: Readonly<Record<string, unknown>>): FormGroup {
  return new FormGroup({
    sku: new FormControl(initialValue['sku'] ?? null),
    quantity: new FormControl(initialValue['quantity'] ?? null),
  });
}

describe('createArrayFieldState', () => {
  it('seeds one row per initial value, and the FormArray mirrors them', () => {
    const state = createArrayFieldState(ARRAY_DEFINITION, [{ sku: 'A1', quantity: 2 }, { sku: 'B2', quantity: 5 }], buildRowGroup);

    expect(state.items()).toHaveLength(2);
    expect(state.formArray.length).toBe(2);
    expect(state.formArray.at(0).value).toEqual({ sku: 'A1', quantity: 2 });
    expect(state.formArray.at(1).value).toEqual({ sku: 'B2', quantity: 5 });
  });

  it('gives each row a distinct, stable itemId', () => {
    const state = createArrayFieldState(ARRAY_DEFINITION, [{ sku: 'A1' }, { sku: 'B2' }], buildRowGroup);
    const [first, second] = state.items();

    expect(first.itemId).not.toBe(second.itemId);
  });

  it('addItem appends a new row without touching existing ones', () => {
    const state = createArrayFieldState(ARRAY_DEFINITION, [{ sku: 'A1' }], buildRowGroup);
    const originalFirstGroup = state.items()[0].group;

    state.addItem({ sku: 'B2' });

    expect(state.items()).toHaveLength(2);
    expect(state.formArray.length).toBe(2);
    expect(state.items()[0].group).toBe(originalFirstGroup); // same instance, not rebuilt
    expect(state.formArray.at(1).value).toEqual({ sku: 'B2', quantity: null });
  });

  it('removeItem drops exactly the matching row by id, keeping the others and their values intact', () => {
    const state = createArrayFieldState(ARRAY_DEFINITION, [{ sku: 'A1' }, { sku: 'B2' }, { sku: 'C3' }], buildRowGroup);
    const [, middle] = state.items();

    middle.group.get('sku')?.setValue('EDITED');
    state.removeItem(middle.itemId);

    expect(state.items().map((item) => item.group.get('sku')?.value)).toEqual(['A1', 'C3']);
    expect(state.formArray.length).toBe(2);
  });

  it('moveItem reorders rows WITHOUT remapping any row to the wrong values -- the classic "reorder loses data" bug this exists to prevent', () => {
    const state = createArrayFieldState(ARRAY_DEFINITION, [{ sku: 'FIRST' }, { sku: 'SECOND' }, { sku: 'THIRD' }], buildRowGroup);
    const [first] = state.items();

    // Edit a value BEFORE reordering -- a naive index-based reorder would attach this edit to
    // whatever ends up at the OLD index instead of following the row it was actually made on.
    first.group.get('sku')?.setValue('FIRST-EDITED');

    state.moveItem(first.itemId, 2); // move "first" to the end

    const skusInOrder = state.items().map((item) => item.group.get('sku')?.value);
    expect(skusInOrder).toEqual(['SECOND', 'THIRD', 'FIRST-EDITED']);

    // The FormArray's own control order must match, and must be the SAME group instances.
    expect(state.formArray.at(2)).toBe(first.group);
    expect(state.formArray.at(2).value).toEqual({ sku: 'FIRST-EDITED', quantity: null });
  });

  it('moveItem is a no-op for an unknown itemId or an out-of-range index', () => {
    const state = createArrayFieldState(ARRAY_DEFINITION, [{ sku: 'A1' }, { sku: 'B2' }], buildRowGroup);
    const before = state.items();

    state.moveItem('does-not-exist', 0);
    state.moveItem(before[0].itemId, 99);

    expect(state.items()).toEqual(before);
  });
});
