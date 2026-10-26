import { FormArray, Validators } from '@angular/forms';
import type { ArrayFieldDefinition } from '../../../contracts/collection';
import type { FormDefinition } from '../../../contracts/configuration';
import { getArrayFieldState } from '../../collections/form-array';
import { buildFormGroup } from './build-form-group';

describe('buildFormGroup', () => {
  const definition: FormDefinition = {
    id: 'test-form',
    fields: [
      { key: 'name', fieldType: 'text', required: true },
      { key: 'notes', fieldType: 'text' },
    ],
  };

  it('creates one control per field, seeded from the initial value', () => {
    const form = buildFormGroup(definition, { name: 'Alice' });

    expect(form.get('name')?.value).toBe('Alice');
    expect(form.get('notes')?.value).toBeNull();
  });

  it('applies Validators.required only to fields marked required', () => {
    const form = buildFormGroup(definition);

    expect(form.get('name')?.valid).toBe(false);
    expect(form.get('notes')?.valid).toBe(true);

    form.get('name')?.setValue('Bob');
    expect(form.get('name')?.valid).toBe(true);
  });

  it('applies extra sync validators from the field definition alongside required', () => {
    const withEmail: FormDefinition = {
      id: 'contact-form',
      fields: [{ key: 'email', fieldType: 'text', required: true, validators: [Validators.email] }],
    };

    const form = buildFormGroup(withEmail, { email: 'not-an-email' });

    expect(form.get('email')?.hasError('email')).toBe(true);

    form.get('email')?.setValue('real@example.com');
    expect(form.get('email')?.valid).toBe(true);
  });

  it('applies cross-field group validators from the form definition', () => {
    const matchingFields: FormDefinition = {
      id: 'password-form',
      fields: [
        { key: 'password', fieldType: 'text' },
        { key: 'confirm', fieldType: 'text' },
      ],
      groupValidators: [(group) => (group.get('password')?.value === group.get('confirm')?.value ? null : { mismatch: true })],
    };

    const form = buildFormGroup(matchingFields, { password: 'a', confirm: 'b' });
    expect(form.hasError('mismatch')).toBe(true);

    form.get('confirm')?.setValue('a');
    expect(form.hasError('mismatch')).toBe(false);
  });

  it('builds a real FormArray for an array field, seeded from its initial rows, with a retrievable ArrayFieldState', () => {
    const withLineItems: FormDefinition = {
      id: 'invoice-form',
      fields: [
        { key: 'customer', fieldType: 'text', required: true },
        {
          kind: 'array',
          key: 'lineItems',
          itemDefinition: { id: 'line-item', fields: [{ key: 'sku', fieldType: 'text' }] },
        } as ArrayFieldDefinition,
      ],
    };

    const form = buildFormGroup(withLineItems, { customer: 'Acme', lineItems: [{ sku: 'A1' }, { sku: 'B2' }] });
    const lineItems = form.get('lineItems') as FormArray;

    expect(lineItems).toBeInstanceOf(FormArray);
    expect(lineItems.length).toBe(2);
    expect(lineItems.at(0).value).toEqual({ sku: 'A1' });

    const state = getArrayFieldState(lineItems);
    expect(state?.items()).toHaveLength(2);

    state?.addItem({ sku: 'C3' });
    expect(lineItems.length).toBe(3);
  });

  it('supports a row that itself contains another array field (nested collections), via recursive row-group building', () => {
    const nested: FormDefinition = {
      id: 'order-form',
      fields: [
        {
          kind: 'array',
          key: 'shipments',
          itemDefinition: {
            id: 'shipment',
            fields: [
              { key: 'carrier', fieldType: 'text' },
              { kind: 'array', key: 'packages', itemDefinition: { id: 'package', fields: [{ key: 'weight', fieldType: 'text' }] } } as ArrayFieldDefinition,
            ],
          },
        } as ArrayFieldDefinition,
      ],
    };

    const form = buildFormGroup(nested, { shipments: [{ carrier: 'DHL', packages: [{ weight: '2kg' }] }] });
    const shipments = form.get('shipments') as FormArray;
    const firstShipmentPackages = shipments.at(0).get('packages') as FormArray;

    expect(firstShipmentPackages).toBeInstanceOf(FormArray);
    expect(firstShipmentPackages.at(0).value).toEqual({ weight: '2kg' });
  });
});
