import { type Signal, signal } from '@angular/core';
import { FormArray, type FormGroup } from '@angular/forms';
import type { ArrayFieldDefinition, ArrayItem } from '../../../contracts/collection';
import type { FormDefinition } from '../../../contracts/configuration';
import { generateItemId } from '../item-identity';

/** Builds the `FormGroup` for one row -- injected rather than imported directly, so this module never depends on `control-tree-factory` (which needs to depend on THIS module to build an array field in the first place; this callback is how that cycle is avoided). */
export type RowGroupFactory = (itemDefinition: FormDefinition, initialValue: Readonly<Record<string, unknown>>) => FormGroup;

export interface ArrayFieldState {
  readonly items: Signal<readonly ArrayItem[]>;
  readonly formArray: FormArray;
  addItem(initialValue?: Readonly<Record<string, unknown>>): void;
  removeItem(itemId: string): void;
  moveItem(itemId: string, toIndex: number): void;
}

function buildItem(definition: ArrayFieldDefinition, initialValue: Readonly<Record<string, unknown>>, buildRowGroup: RowGroupFactory): ArrayItem {
  return { itemId: generateItemId(definition.key), group: buildRowGroup(definition.itemDefinition, initialValue) };
}

/**
 * Owns one repeatable section's rows: a reactive `items` list pairing each row's `FormGroup` with
 * a stable id, and a REAL `FormArray` kept in sync with it. `addItem`/`removeItem`/`moveItem` only
 * ever splice the `items` array -- an EXISTING row's `FormGroup` instance is never rebuilt, so its
 * validators/dirty-state/subscriptions survive every reorder (architecture §7.5).
 */
export function createArrayFieldState(
  definition: ArrayFieldDefinition,
  initialValues: readonly Readonly<Record<string, unknown>>[],
  buildRowGroup: RowGroupFactory,
): ArrayFieldState {
  const internalItems = signal<readonly ArrayItem[]>(initialValues.map((value) => buildItem(definition, value, buildRowGroup)));
  const formArray = new FormArray(internalItems().map((item) => item.group));

  function syncFormArray(next: readonly ArrayItem[]): void {
    while (formArray.length) {
      formArray.removeAt(0, { emitEvent: false });
    }

    next.forEach((item) => formArray.push(item.group, { emitEvent: false }));
    formArray.updateValueAndValidity();
  }

  return {
    items: internalItems.asReadonly(),
    formArray,
    addItem: (initialValue = {}) => {
      const next = [...internalItems(), buildItem(definition, initialValue, buildRowGroup)];
      internalItems.set(next);
      syncFormArray(next);
    },
    removeItem: (itemId) => {
      const next = internalItems().filter((item) => item.itemId !== itemId);
      internalItems.set(next);
      syncFormArray(next);
    },
    moveItem: (itemId, toIndex) => {
      const current = internalItems();
      const fromIndex = current.findIndex((item) => item.itemId === itemId);

      if (fromIndex === -1 || toIndex < 0 || toIndex >= current.length) {
        return;
      }

      const next = [...current];
      const [moved] = next.splice(fromIndex, 1);
      next.splice(toIndex, 0, moved);
      internalItems.set(next);
      syncFormArray(next);
    },
  };
}
