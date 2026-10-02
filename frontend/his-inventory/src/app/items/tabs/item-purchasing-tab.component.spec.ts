import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ConfirmDialogService, PermissionService, ToastService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { Item, Item360Supplier, ItemUnitConversion, UpdateItemRequest } from '../item.models';
import { ItemService } from '../item.service';
import { ItemPurchasingTabComponent } from './item-purchasing-tab.component';

const ITEM: Item = {
  id: 'item-1',
  code: 'ITEM-1',
  name: 'Acme gloves',
  arabicName: null,
  description: 'Nitrile',
  barcode: null,
  gtin: '05012345678900',
  udiDeviceIdentifier: null,
  udiIssuingAgency: null,
  categoryId: 'cat-1',
  categoryName: 'Consumables',
  categoryArabicName: null,
  baseUomId: 'uom-1',
  baseUomCode: 'BOX',
  lotTrackingRequired: true,
  expiryTrackingRequired: true,
  serialTrackingRequired: false,
  manufacturerId: 'man-7',
  type: 'Consumable',
  minQuantity: 12,
  unitsPerCarton: 24,
  isActive: true,
  createdAt: '2026-01-01T00:00:00Z',
  tags: [],
} as Item;

const CONVERSION: ItemUnitConversion = {
  id: 'conv-1',
  itemId: 'item-1',
  fromUomId: 'uom-2',
  fromUomCode: 'CTN',
  toUomId: 'uom-1',
  toUomCode: 'BOX',
  factor: 24,
  conversionType: 'Purchase',
  effectiveDate: '2026-01-01',
  isActive: true,
};

const SUPPLIER: Item360Supplier = {
  supplierId: 'sup-1',
  supplierCode: 'SUP-1',
  supplierName: 'Acme Medical',
  isPreferred: true,
  isApproved: true,
  leadTimeDays: 7,
  lastPrice: 12.5,
  currency: 'SAR',
  lastPriceEffectiveDate: '2026-02-01',
  lastReceiptUnitCost: 12.75,
  lastReceiptAt: '2026-02-20T00:00:00Z',
};

/**
 * What is pinned here is the set of things that were wrong or unreachable before this tab existed:
 * the reorder point could not be changed without submitting eight other sections, the unit
 * conversions had no route at all once `/items/:id` became the workspace, and a conversion could be
 * removed with one click and no question asked.
 */
describe('ItemPurchasingTabComponent', () => {
  const itemService = {
    update: jest.fn(),
    listUnitsOfMeasure: jest.fn(),
    listUnitConversions: jest.fn(),
    createUnitConversion: jest.fn(),
    deleteUnitConversion: jest.fn(),
  };
  const confirmDialog = { confirm: jest.fn() };
  const toast = { success: jest.fn(), error: jest.fn(), info: jest.fn() };

  let permissions: Set<string>;

  function create(item: Item = ITEM) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: ItemService, useValue: itemService },
        { provide: ConfirmDialogService, useValue: confirmDialog },
        { provide: ToastService, useValue: toast },
        { provide: PermissionService, useValue: { hasPermission: (code: string) => permissions.has(code) } },
      ],
    });

    const fixture = TestBed.createComponent(ItemPurchasingTabComponent);
    fixture.componentRef.setInput('itemRecord', item);
    fixture.componentRef.setInput('suppliers', [SUPPLIER]);
    fixture.componentRef.setInput('orderParams', { itemId: 'item-1', warehouseId: 'wh-1' });
    fixture.detectChanges();
    return fixture;
  }

  function internals(fixture: ReturnType<typeof create>) {
    return fixture.componentInstance as unknown as {
      reorder: { patchValue: (v: Record<string, unknown>) => void; getRawValue: () => Record<string, unknown> };
      newConversion: { patchValue: (v: Record<string, unknown>) => void; invalid: boolean };
      saveReorder: () => void;
      addConversion: () => void;
      removeConversion: (conversion: ItemUnitConversion) => Promise<void>;
      conversions: () => ItemUnitConversion[];
      reorderError: () => string | null;
      orderParamsFor: (supplierId: string) => Record<string, string>;
    };
  }

  function sentUpdate(): UpdateItemRequest {
    return itemService.update.mock.calls[0][0] as UpdateItemRequest;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    permissions = new Set([
      'inventory:items:write',
      'inventory:unit-conversions:read',
      'inventory:unit-conversions:write',
      'inventory:purchase-orders:write',
    ]);
    itemService.update.mockReturnValue(of(void 0));
    itemService.listUnitsOfMeasure.mockReturnValue(of([{ id: 'uom-1', name: 'Box', code: 'BOX', arabicName: null }]));
    itemService.listUnitConversions.mockReturnValue(of([CONVERSION]));
    itemService.createUnitConversion.mockReturnValue(of({ id: 'conv-2' }));
    itemService.deleteUnitConversion.mockReturnValue(of(void 0));
    confirmDialog.confirm.mockResolvedValue(true);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  describe('the reorder and packaging section', () => {
    it('sends the whole item with only these two fields changed', () => {
      const fixture = create();
      const page = internals(fixture);

      page.reorder.patchValue({ minQuantity: 20, unitsPerCarton: 48 });
      page.saveReorder();

      const sent = sentUpdate();
      expect(sent.minQuantity).toBe(20);
      expect(sent.unitsPerCarton).toBe(48);
      // The old form submitted all nine sections at once, and sent manufacturerId as a literal null.
      expect(sent.manufacturerId).toBe('man-7');
      expect(sent.name).toBe('Acme gloves');
      expect(sent.gtin).toBe('05012345678900');
    });

    it('refills from the item it is handed, so a save elsewhere is not overwritten', () => {
      const fixture = create();

      fixture.componentRef.setInput('itemRecord', { ...ITEM, minQuantity: 99 });
      fixture.detectChanges();

      expect(internals(fixture).reorder.getRawValue()['minQuantity']).toBe(99);
    });

    it('reports a failed save against the section', () => {
      itemService.update.mockReturnValue(throwError(() => new Error('nope')));
      const fixture = create();
      const page = internals(fixture);

      page.reorder.patchValue({ minQuantity: 20 });
      page.saveReorder();

      expect(page.reorderError()).toBe('items.form.saveError');
    });
  });

  describe('the unit conversions panel', () => {
    it('reads this item conversions once it is on screen', () => {
      // There is no other route to these: /items/:id is the workspace now, so the form that used to
      // carry them is reachable only for creating an item.
      const fixture = create();

      expect(itemService.listUnitConversions).toHaveBeenCalledWith('item-1');
      expect(internals(fixture).conversions().length).toBe(1);
    });

    it('does not read them for someone without inventory:unit-conversions:read', () => {
      permissions = new Set(['inventory:items:write']);
      create();

      expect(itemService.listUnitConversions).not.toHaveBeenCalled();
    });

    it('does not re-read them when the same item is handed down again', () => {
      const fixture = create();

      fixture.componentRef.setInput('itemRecord', { ...ITEM, minQuantity: 99 });
      fixture.detectChanges();

      expect(itemService.listUnitConversions).toHaveBeenCalledTimes(1);
    });

    it('adds a conversion against this item, dated today, and re-reads the list', () => {
      const fixture = create();
      const page = internals(fixture);

      page.newConversion.patchValue({
        fromUomId: 'uom-2',
        toUomId: 'uom-1',
        factor: 24,
        conversionType: 'Purchase',
      });
      page.addConversion();

      expect(itemService.createUnitConversion).toHaveBeenCalledWith(
        'item-1',
        expect.objectContaining({ fromUomId: 'uom-2', toUomId: 'uom-1', factor: 24, conversionType: 'Purchase' }),
        expect.any(String),
      );
      expect(itemService.listUnitConversions).toHaveBeenCalledTimes(2);
    });

    it('does not post an incomplete conversion', () => {
      const fixture = create();

      internals(fixture).addConversion();

      expect(itemService.createUnitConversion).not.toHaveBeenCalled();
    });

    it('asks before removing one, because it changes the arithmetic on every future receipt', async () => {
      const fixture = create();

      await internals(fixture).removeConversion(CONVERSION);

      expect(confirmDialog.confirm).toHaveBeenCalledWith(expect.objectContaining({ variant: 'danger' }));
      expect(itemService.deleteUnitConversion).toHaveBeenCalledWith('item-1', 'conv-1');
    });

    it('does nothing when the confirmation is declined', async () => {
      confirmDialog.confirm.mockResolvedValue(false);
      const fixture = create();

      await internals(fixture).removeConversion(CONVERSION);

      expect(itemService.deleteUnitConversion).not.toHaveBeenCalled();
    });
  });

  describe('the suppliers panel', () => {
    it('carries the item and warehouse into a purchase order for the supplier in that row', () => {
      const fixture = create();

      expect(internals(fixture).orderParamsFor('sup-1')).toEqual({
        itemId: 'item-1',
        warehouseId: 'wh-1',
        supplierId: 'sup-1',
      });
    });

    it('reads nothing of its own -- the rows come from the page /360 call', () => {
      create();

      expect(itemService.update).not.toHaveBeenCalled();
    });
  });
});
