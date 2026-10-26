import type { FormArray } from '@angular/forms';
import type { ArrayFieldDefinition } from '../../contracts/collection';
import type { FormDefinition } from '../../contracts/configuration';
import { buildFormGroup } from '../../dynamic-form/engine/control-tree-factory';
import { type ArrayFieldState, getArrayFieldState } from '../../dynamic-form/collections/form-array';

function requireArrayState(formArray: FormArray): ArrayFieldState {
  const state = getArrayFieldState(formArray);

  if (!state) {
    throw new Error('Expected a registered ArrayFieldState for this FormArray.');
  }

  return state;
}

/** Architecture Phase 6 gate item: "performance tests on large forms." Generous threshold -- this guards against an accidental O(n^2)/recursive-explosion regression, not a tight perf budget. */
describe('a large flat form builds and updates within a sane time budget', () => {
  it('builds 300 fields and applies 300 value changes in well under a second', () => {
    const definition: FormDefinition = {
      id: 'large-form',
      fields: Array.from({ length: 300 }, (_, i) => ({ key: `field_${i}`, fieldType: 'text' })),
    };

    const start = performance.now();
    const form = buildFormGroup(definition);

    for (let i = 0; i < 300; i++) {
      form.get(`field_${i}`)?.setValue(`value-${i}`);
    }

    const elapsedMs = performance.now() - start;

    expect(form.get('field_299')?.value).toBe('value-299');
    expect(elapsedMs).toBeLessThan(1000);
  });
});

describe('deeply nested array collections (3 levels) preserve identity and values at every level', () => {
  const PACKAGE_DEFINITION: FormDefinition = { id: 'package', fields: [{ key: 'weight', fieldType: 'text' }] };
  const SHIPMENT_DEFINITION: FormDefinition = {
    id: 'shipment',
    fields: [
      { key: 'carrier', fieldType: 'text' },
      { kind: 'array', key: 'packages', itemDefinition: PACKAGE_DEFINITION } as ArrayFieldDefinition,
    ],
  };
  const ORDER_DEFINITION: FormDefinition = {
    id: 'order',
    fields: [{ kind: 'array', key: 'shipments', itemDefinition: SHIPMENT_DEFINITION } as ArrayFieldDefinition],
  };

  it('reorders the OUTER array without disturbing any INNER array row', () => {
    const form = buildFormGroup(ORDER_DEFINITION, {
      shipments: [
        { carrier: 'DHL', packages: [{ weight: '1kg' }, { weight: '2kg' }] },
        { carrier: 'FedEx', packages: [{ weight: '3kg' }] },
      ],
    });

    const shipments = form.get('shipments') as FormArray;
    const shipmentState = requireArrayState(shipments);
    const [firstShipment] = shipmentState.items();

    shipmentState.moveItem(firstShipment.itemId, 1); // DHL shipment moves to the end

    expect(form.getRawValue()).toEqual({
      shipments: [
        { carrier: 'FedEx', packages: [{ weight: '3kg' }] },
        { carrier: 'DHL', packages: [{ weight: '1kg' }, { weight: '2kg' }] },
      ],
    });

    // The DHL shipment's OWN inner packages array is still fully intact and independently editable.
    const dhlPackages = (shipments.at(1) as unknown as { get: (key: string) => FormArray }).get('packages');
    const packageState = requireArrayState(dhlPackages);
    packageState.addItem({ weight: '4kg' });

    expect(form.getRawValue()).toEqual({
      shipments: [
        { carrier: 'FedEx', packages: [{ weight: '3kg' }] },
        { carrier: 'DHL', packages: [{ weight: '1kg' }, { weight: '2kg' }, { weight: '4kg' }] },
      ],
    });
  });
});
