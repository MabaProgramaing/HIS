import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import {
  ConfirmDialogService, GREENLAND_APP_CONFIG, PermissionService, ToastService, type GreenLandAppConfig,
} from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { ItemBarcode } from '../../barcodes/barcode.models';
import { BarcodeService } from '../../barcodes/barcode.service';
import { RfidService } from '../../rfid/rfid.service';
import { Item, UpdateItemRequest } from '../item.models';
import { ItemService } from '../item.service';
import { ItemIdentificationTabComponent } from './item-identification-tab.component';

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
  gtin: null,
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

const BARCODE: ItemBarcode = {
  id: 'bc-1',
  itemId: 'item-1',
  itemCode: 'ITEM-1',
  itemName: 'Acme gloves',
  itemArabicName: null,
  code: '5012345678900',
  type: 'Ean13',
  unitsPerScan: 1,
  isPrimary: true,
  isActive: true,
  notes: null,
};

/**
 * The tab's job is to put three destinations on one panel each -- the item's global identifiers,
 * its barcodes, its RFID tags -- without widening what a user may see and without transcribing a
 * code by hand. Those are the things pinned here.
 */
describe('ItemIdentificationTabComponent', () => {
  const itemService = { update: jest.fn() };
  const barcodeService = { list: jest.fn(), add: jest.fn(), deactivate: jest.fn() };
  const rfidService = { listTags: jest.fn() };
  const confirmDialog = { confirm: jest.fn() };
  const toast = { success: jest.fn(), error: jest.fn(), info: jest.fn() };

  let permissions: Set<string>;

  function create() {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: ItemService, useValue: itemService },
        { provide: BarcodeService, useValue: barcodeService },
        { provide: RfidService, useValue: rfidService },
        { provide: ConfirmDialogService, useValue: confirmDialog },
        { provide: ToastService, useValue: toast },
        { provide: PermissionService, useValue: { hasPermission: (code: string) => permissions.has(code) } },
        { provide: GREENLAND_APP_CONFIG, useValue: testConfig },
      ],
    });

    const fixture = TestBed.createComponent(ItemIdentificationTabComponent);
    fixture.componentRef.setInput('itemRecord', ITEM);
    fixture.detectChanges();
    return fixture;
  }

  function internals(fixture: ReturnType<typeof create>) {
    return fixture.componentInstance as unknown as {
      identifiers: {
        patchValue: (v: Record<string, unknown>) => void;
        invalid: boolean;
        errors: Record<string, unknown> | null;
      };
      newBarcode: { patchValue: (v: Record<string, unknown>) => void; getRawValue: () => Record<string, unknown> };
      saveIdentifiers: () => void;
      addBarcode: () => void;
      deactivate: (barcode: ItemBarcode) => Promise<void>;
      onScanned: (code: string) => void;
      barcodes: () => ItemBarcode[];
      identifiersError: () => string | null;
    };
  }

  function sentUpdate(): UpdateItemRequest {
    return itemService.update.mock.calls[0][0] as UpdateItemRequest;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    permissions = new Set(['inventory:barcodes:read', 'inventory:barcodes:write', 'inventory:rfid:read']);
    itemService.update.mockReturnValue(of(void 0));
    barcodeService.list.mockReturnValue(of([BARCODE]));
    barcodeService.add.mockReturnValue(of(void 0));
    barcodeService.deactivate.mockReturnValue(of(void 0));
    rfidService.listTags.mockReturnValue(of([]));
    confirmDialog.confirm.mockResolvedValue(true);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  describe('what it reads, and when', () => {
    it('loads the barcodes and tags for this item when it is first shown', () => {
      // First render is the lazy boundary: the shell builds this on the first visit to the tab.
      // Neither list is part of the /360 payload the page already holds.
      create();

      expect(barcodeService.list).toHaveBeenCalledWith('item-1');
      expect(rfidService.listTags).toHaveBeenCalledWith({ itemId: 'item-1' });
    });

    it('does not re-read the lists when the same item is handed down again', () => {
      // The page reloads /360 after every section save and passes a fresh object. Neither a
      // barcode nor a tag can change because a name was edited, so refetching both is pure cost.
      const fixture = create();

      fixture.componentRef.setInput('itemRecord', { ...ITEM, name: 'Acme gloves, large' });
      fixture.detectChanges();

      expect(barcodeService.list).toHaveBeenCalledTimes(1);
      expect(rfidService.listTags).toHaveBeenCalledTimes(1);
    });

    it('re-reads the lists when it is pointed at a different item', () => {
      const fixture = create();

      fixture.componentRef.setInput('itemRecord', { ...ITEM, id: 'item-2' });
      fixture.detectChanges();

      expect(barcodeService.list).toHaveBeenLastCalledWith('item-2');
      expect(rfidService.listTags).toHaveBeenLastCalledWith({ itemId: 'item-2' });
    });

    it('does not read what the user may not see', () => {
      // The route guard only checks inventory:items:read, so merging these panels in here would
      // otherwise hand a user data their own route previously refused them.
      permissions = new Set(['inventory:items:read']);
      create();

      expect(barcodeService.list).not.toHaveBeenCalled();
      expect(rfidService.listTags).not.toHaveBeenCalled();
    });
  });

  describe('the identifiers section', () => {
    it('sends the whole item with only the identifiers changed', () => {
      const fixture = create();
      const page = internals(fixture);

      page.identifiers.patchValue({ gtin: '05012345678900', udiDeviceIdentifier: 'UDI-9', udiIssuingAgency: 'Gs1' });
      page.saveIdentifiers();

      const sent = sentUpdate();
      expect(sent.gtin).toBe('05012345678900');
      expect(sent.udiDeviceIdentifier).toBe('UDI-9');
      expect(sent.udiIssuingAgency).toBe('Gs1');
      // Everything this panel does not render travels unchanged.
      expect(sent.manufacturerId).toBe('man-7');
      expect(sent.name).toBe('Acme gloves');
      expect(sent.unitsPerCarton).toBe(24);
    });

    it('treats a cleared identifier as absent rather than blank', () => {
      const fixture = create();
      const page = internals(fixture);

      page.identifiers.patchValue({ gtin: '', udiDeviceIdentifier: '  ', udiIssuingAgency: null });
      page.saveIdentifiers();

      const sent = sentUpdate();
      expect(sent.gtin).toBeNull();
      expect(sent.udiDeviceIdentifier).toBeNull();
      expect(sent.udiIssuingAgency).toBeNull();
    });

    it('refuses half a UDI pair', () => {
      // An identifier cannot be decoded without knowing whose scheme it follows, so half of one is
      // a record that looks populated and is not usable. Same rule as the create form, now shared.
      const fixture = create();
      const page = internals(fixture);

      page.identifiers.patchValue({ udiDeviceIdentifier: 'UDI-9', udiIssuingAgency: null });

      expect(page.identifiers.errors?.['udiIncomplete']).toBe(true);

      page.identifiers.patchValue({ udiIssuingAgency: 'Gs1' });
      expect(page.identifiers.errors).toBeNull();
    });

    it('reports a failed save against the section', () => {
      itemService.update.mockReturnValue(throwError(() => new Error('nope')));
      const fixture = create();
      const page = internals(fixture);

      page.identifiers.patchValue({ gtin: '05012345678900' });
      page.saveIdentifiers();

      expect(page.identifiersError()).toBe('items.form.saveError');
    });
  });

  describe('adding a barcode by scan', () => {
    it('puts a scanned code into the field', () => {
      // The directive clears its own field and emits, so the tab is what puts the code where the
      // form can see it.
      const fixture = create();
      const page = internals(fixture);

      page.onScanned('5099876543210');

      expect(page.newBarcode.getRawValue()['code']).toBe('5099876543210');
    });

    it('registers the code against this item and re-reads the list', () => {
      const fixture = create();
      const page = internals(fixture);

      page.onScanned('5099876543210');
      page.addBarcode();

      expect(barcodeService.add).toHaveBeenCalledWith(
        expect.objectContaining({ itemId: 'item-1', code: '5099876543210', unitsPerScan: 1, isPrimary: false }),
        expect.any(String),
      );
      expect(barcodeService.list).toHaveBeenCalledTimes(2);
    });

    it('sends an idempotency key, because a scanner can fire twice', () => {
      const fixture = create();
      const page = internals(fixture);

      page.onScanned('5099876543210');
      page.addBarcode();

      expect(barcodeService.add.mock.calls[0][1]).toEqual(expect.any(String));
      expect((barcodeService.add.mock.calls[0][1] as string).length).toBeGreaterThan(0);
    });

    it('does not post an empty code', () => {
      const fixture = create();

      internals(fixture).addBarcode();

      expect(barcodeService.add).not.toHaveBeenCalled();
    });
  });

  describe('deactivating a barcode', () => {
    it('asks first, because the code stops resolving at the scanner', async () => {
      const fixture = create();

      await internals(fixture).deactivate(BARCODE);

      expect(confirmDialog.confirm).toHaveBeenCalledWith(expect.objectContaining({ variant: 'danger' }));
      expect(barcodeService.deactivate).toHaveBeenCalledWith('bc-1', expect.any(String));
    });

    it('does nothing when the confirmation is declined', async () => {
      confirmDialog.confirm.mockResolvedValue(false);
      const fixture = create();

      await internals(fixture).deactivate(BARCODE);

      expect(barcodeService.deactivate).not.toHaveBeenCalled();
    });
  });
});
