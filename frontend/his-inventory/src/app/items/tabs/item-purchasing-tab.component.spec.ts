import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import {
  ConfirmDialogService, GREENLAND_APP_CONFIG, PermissionService, ToastService, type GreenLandAppConfig,
} from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { StockParLevel } from '../../replenishment/replenishment.models';
import { SupplierItem, UpdateSupplierItemRequest } from '../../suppliers/supplier-item.models';
import { SupplierService } from '../../suppliers/supplier.service';
import { ReplenishmentService } from '../../replenishment/replenishment.service';
import { WarehouseService } from '../../warehouses/warehouse.service';
import { Item, Item360Supplier, ItemUnitConversion, UpdateItemRequest } from '../item.models';
import { ItemService } from '../item.service';
import { ItemPurchasingTabComponent } from './item-purchasing-tab.component';

const testConfig: GreenLandAppConfig = {
  apiBaseUrl: 'http://localhost:5080/api/v1',
  shellUrl: 'http://localhost:4200',
  moduleCode: 'test',
  production: false,
};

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

const PAR_LEVEL: StockParLevel = {
  id: 'par-1',
  itemId: 'item-1',
  itemCode: 'ITEM-1',
  itemName: 'Acme gloves',
  itemArabicName: null,
  warehouseId: 'wh-1',
  warehouseName: 'Main store',
  warehouseArabicName: null,
  locationId: null,
  method: 'ParLevel',
  reorderPoint: 10,
  parQuantity: 40,
  safetyStock: 5,
  isActive: true,
  notes: null,
  lastReviewedAt: null,
  quantityOnHand: 8,
  isBreached: true,
  suggestedQuantity: 32,
};

const TERMS: SupplierItem = {
  id: 'si-1',
  supplierId: 'sup-1',
  itemId: 'item-1',
  itemCode: 'ITEM-1',
  itemName: 'Acme gloves',
  supplierPartNumber: 'ACME-GL-500',
  purchaseUomId: 'uom-2',
  packSize: 24,
  leadTimeDays: 7,
  minimumOrderQuantity: 2,
  lastPrice: 12.5,
  currency: 'SAR',
  lastPriceEffectiveDate: '2026-02-01',
  isApproved: true,
  isPreferred: true,
};

const WAREHOUSES = [
  { id: 'wh-1', code: 'MAIN', name: 'Main store', arabicName: null },
  { id: 'wh-2', code: 'WARD', name: 'Ward cupboard', arabicName: null },
];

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
  const replenishmentService = {
    listParLevels: jest.fn(),
    createParLevel: jest.fn(),
    updateParLevel: jest.fn(),
    deactivateParLevel: jest.fn(),
  };
  const warehouseService = { list: jest.fn() };
  const supplierService = { listSuppliersForItem: jest.fn(), updateCatalogItem: jest.fn() };
  const confirmDialog = { confirm: jest.fn() };
  const toast = { success: jest.fn(), error: jest.fn(), info: jest.fn() };

  let permissions: Set<string>;

  function create(item: Item = ITEM) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: ItemService, useValue: itemService },
        { provide: ReplenishmentService, useValue: replenishmentService },
        { provide: WarehouseService, useValue: warehouseService },
        { provide: SupplierService, useValue: supplierService },
        { provide: ConfirmDialogService, useValue: confirmDialog },
        { provide: ToastService, useValue: toast },
        { provide: PermissionService, useValue: { hasPermission: (code: string) => permissions.has(code) } },
        { provide: GREENLAND_APP_CONFIG, useValue: testConfig },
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
      parLevels: () => StockParLevel[];
      warehousesWithoutLevel: () => { id: string }[];
      openParLevel: (level: StockParLevel | null) => void;
      saveParLevel: () => void;
      deactivateParLevel: (level: StockParLevel) => Promise<void>;
      parLevel: { patchValue: (v: Record<string, unknown>) => void; getRawValue: () => Record<string, unknown> };
      parDrawerOpen: () => boolean;
      termsFor: (supplierId: string) => SupplierItem | null;
      openTerms: (terms: SupplierItem) => void;
      saveTerms: () => void;
      supplierTerms: { patchValue: (v: Record<string, unknown>) => void };
      termsDrawerOpen: () => boolean;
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
      'inventory:parlevels:read',
      'inventory:parlevels:write',
      'inventory:supplier-items:read',
      'inventory:supplier-items:write',
    ]);
    itemService.update.mockReturnValue(of(void 0));
    itemService.listUnitsOfMeasure.mockReturnValue(of([{ id: 'uom-1', name: 'Box', code: 'BOX', arabicName: null }]));
    itemService.listUnitConversions.mockReturnValue(of([CONVERSION]));
    itemService.createUnitConversion.mockReturnValue(of({ id: 'conv-2' }));
    itemService.deleteUnitConversion.mockReturnValue(of(void 0));
    replenishmentService.listParLevels.mockReturnValue(of([PAR_LEVEL]));
    replenishmentService.createParLevel.mockReturnValue(of(void 0));
    replenishmentService.updateParLevel.mockReturnValue(of(void 0));
    replenishmentService.deactivateParLevel.mockReturnValue(of(void 0));
    warehouseService.list.mockReturnValue(of(WAREHOUSES));
    supplierService.listSuppliersForItem.mockReturnValue(of([TERMS]));
    supplierService.updateCatalogItem.mockReturnValue(of(void 0));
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

  describe('the par levels panel', () => {
    it('reads only this item levels, not every level in the facility', () => {
      create();

      expect(replenishmentService.listParLevels).toHaveBeenCalledWith({ itemId: 'item-1' });
    });

    it('does not read them for someone without inventory:parlevels:read', () => {
      permissions = new Set(['inventory:items:write']);
      create();

      expect(replenishmentService.listParLevels).not.toHaveBeenCalled();
      expect(warehouseService.list).not.toHaveBeenCalled();
    });

    it('offers only warehouses that have no level yet', () => {
      // One level per warehouse is the backend rule, so offering a warehouse that already has one
      // would only produce a rejected save.
      const fixture = create();

      expect(internals(fixture).warehousesWithoutLevel().map((w) => w.id)).toEqual(['wh-2']);
    });

    it('creates a level against this item and the warehouse chosen', () => {
      const fixture = create();
      const page = internals(fixture);

      page.openParLevel(null);
      page.parLevel.patchValue({ warehouseId: 'wh-2', reorderPoint: 4, parQuantity: 16, safetyStock: 2 });
      page.saveParLevel();

      expect(replenishmentService.createParLevel).toHaveBeenCalledWith(
        expect.objectContaining({
          itemId: 'item-1',
          warehouseId: 'wh-2',
          reorderPoint: 4,
          parQuantity: 16,
          safetyStock: 2,
          locationId: null,
        }),
        expect.any(String),
      );
      expect(replenishmentService.listParLevels).toHaveBeenCalledTimes(2);
    });

    it('updates an existing level by id, leaving its warehouse where it is', () => {
      // The update endpoint takes four figures and no warehouse: moving a level is a different act
      // from retuning one.
      const fixture = create();
      const page = internals(fixture);

      page.openParLevel(PAR_LEVEL);
      page.parLevel.patchValue({ reorderPoint: 12, parQuantity: 50 });
      page.saveParLevel();

      expect(replenishmentService.createParLevel).not.toHaveBeenCalled();
      expect(replenishmentService.updateParLevel).toHaveBeenCalledWith('par-1', {
        reorderPoint: 12,
        parQuantity: 50,
        safetyStock: 5,
        notes: null,
      });
    });

    it('opens the drawer on the figures of the row that was clicked', () => {
      const fixture = create();
      const page = internals(fixture);

      page.openParLevel(PAR_LEVEL);

      expect(page.parDrawerOpen()).toBe(true);
      expect(page.parLevel.getRawValue()).toEqual(
        expect.objectContaining({ warehouseId: 'wh-1', reorderPoint: 10, parQuantity: 40, safetyStock: 5 }),
      );
    });

    it('leaves the drawer open when the save fails, so the figures are not lost', () => {
      replenishmentService.updateParLevel.mockReturnValue(throwError(() => new Error('nope')));
      const fixture = create();
      const page = internals(fixture);

      page.openParLevel(PAR_LEVEL);
      page.saveParLevel();

      expect(page.parDrawerOpen()).toBe(true);
      expect(toast.error).toHaveBeenCalled();
    });

    it('asks before deactivating one, because the warehouse falls back to the global minimum', async () => {
      const fixture = create();

      await internals(fixture).deactivateParLevel(PAR_LEVEL);

      expect(confirmDialog.confirm).toHaveBeenCalledWith(expect.objectContaining({ variant: 'danger' }));
      expect(replenishmentService.deactivateParLevel).toHaveBeenCalledWith('par-1', expect.any(String));
    });

    it('does nothing when the confirmation is declined', async () => {
      confirmDialog.confirm.mockResolvedValue(false);
      const fixture = create();

      await internals(fixture).deactivateParLevel(PAR_LEVEL);

      expect(replenishmentService.deactivateParLevel).not.toHaveBeenCalled();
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

    it('reads nothing of its own for the figures -- those come from the page /360 call', () => {
      create();

      expect(itemService.update).not.toHaveBeenCalled();
    });

    it('joins the catalogue row onto the supplier it belongs to', () => {
      const fixture = create();

      expect(internals(fixture).termsFor('sup-1')?.id).toBe('si-1');
      expect(internals(fixture).termsFor('sup-9')).toBeNull();
    });

    it('does not read the catalogue for someone without inventory:supplier-items:read', () => {
      permissions = new Set(['inventory:items:write']);
      create();

      expect(supplierService.listSuppliersForItem).not.toHaveBeenCalled();
    });

    it('carries over the fields the drawer does not show, rather than clearing them', () => {
      // The endpoint writes the whole record. The price, its effective date and the purchase unit
      // are not on this drawer, and a partial payload would wipe all three.
      const fixture = create();
      const page = internals(fixture);

      page.openTerms(TERMS);
      page.supplierTerms.patchValue({ leadTimeDays: 10, packSize: 48 });
      page.saveTerms();

      const [id, sent] = supplierService.updateCatalogItem.mock.calls[0] as [string, UpdateSupplierItemRequest];
      expect(id).toBe('si-1');
      expect(sent.leadTimeDays).toBe(10);
      expect(sent.packSize).toBe(48);
      expect(sent.lastPrice).toBe(12.5);
      expect(sent.currency).toBe('SAR');
      expect(sent.lastPriceEffectiveDate).toBe('2026-02-01');
      expect(sent.purchaseUomId).toBe('uom-2');
    });

    it('treats a cleared part number as absent rather than blank', () => {
      const fixture = create();
      const page = internals(fixture);

      page.openTerms(TERMS);
      page.supplierTerms.patchValue({ supplierPartNumber: '  ' });
      page.saveTerms();

      const sent = supplierService.updateCatalogItem.mock.calls[0][1] as UpdateSupplierItemRequest;
      expect(sent.supplierPartNumber).toBeNull();
    });

    it('leaves the drawer open when the save fails', () => {
      supplierService.updateCatalogItem.mockReturnValue(throwError(() => new Error('nope')));
      const fixture = create();
      const page = internals(fixture);

      page.openTerms(TERMS);
      page.saveTerms();

      expect(page.termsDrawerOpen()).toBe(true);
      expect(toast.error).toHaveBeenCalled();
    });

    it('re-reads the catalogue after a successful save', () => {
      const fixture = create();
      const page = internals(fixture);

      page.openTerms(TERMS);
      page.saveTerms();

      expect(page.termsDrawerOpen()).toBe(false);
      expect(supplierService.listSuppliersForItem).toHaveBeenCalledTimes(2);
    });
  });
});
