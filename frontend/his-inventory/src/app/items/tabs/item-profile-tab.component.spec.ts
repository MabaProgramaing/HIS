import { TestBed } from '@angular/core/testing';
import { LanguageService, PermissionService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { Item, UpdateItemRequest } from '../item.models';
import { ItemService } from '../item.service';
import { ItemProfileTabComponent } from './item-profile-tab.component';

const ITEM: Item = {
  id: 'item-1',
  code: 'ITEM-1',
  name: 'Acme gloves',
  arabicName: 'قفازات',
  description: 'Nitrile, powder free',
  barcode: '5012345678900',
  gtin: '05012345678900',
  udiDeviceIdentifier: 'UDI-1',
  udiIssuingAgency: 'Gs1',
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

/**
 * The point of this tab is that one block of the item can be saved on its own *without* a new
 * endpoint -- the whole item still goes to `PUT /inventory/items/{id}`, with only the edited
 * section's fields changed. What that has to guarantee is that every field the tab does not render
 * survives the round trip, which is exactly what the old form got wrong: it sent
 * `manufacturerId: null` as a literal, so editing an item's name silently cleared its manufacturer.
 */
describe('ItemProfileTabComponent', () => {
  const service = {
    update: jest.fn(),
    listCategories: jest.fn(),
    listUnitsOfMeasure: jest.fn(),
  };

  function create() {
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: ItemService, useValue: service },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: LanguageService, useValue: { language: () => 'en' } },
      ],
    });

    const fixture = TestBed.createComponent(ItemProfileTabComponent);
    fixture.componentRef.setInput('itemRecord', ITEM);
    fixture.detectChanges();
    return fixture;
  }

  function internals(fixture: ReturnType<typeof create>) {
    return fixture.componentInstance as unknown as {
      identification: { patchValue: (v: Record<string, unknown>) => void; markAsDirty: () => void; dirty: boolean };
      tracking: { patchValue: (v: Record<string, unknown>) => void; markAsDirty: () => void };
      saveIdentification: () => void;
      saveTracking: () => void;
      identificationError: () => string | null;
      savingIdentification: () => boolean;
    };
  }

  function sentRequest(): UpdateItemRequest {
    return service.update.mock.calls[0][0] as UpdateItemRequest;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    service.listCategories.mockReturnValue(of([{ id: 'cat-1', code: 'C', name: 'Consumables', arabicName: null, isActive: true }]));
    service.listUnitsOfMeasure.mockReturnValue(of([{ id: 'uom-1', code: 'BOX', name: 'Box', arabicName: null, isActive: true }]));
    service.update.mockReturnValue(of(void 0));
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('loads its reference lists on construction -- the lazy half of the loading design', () => {
    // The shell builds this component on the first visit to the tab, so construction is the lazy
    // boundary. The item itself is not refetched: it comes from the page's single /360 read.
    create();

    expect(service.listCategories).toHaveBeenCalledTimes(1);
    expect(service.listUnitsOfMeasure).toHaveBeenCalledTimes(1);
  });

  describe('saving the identification section', () => {
    it('sends the whole item with only that section changed', () => {
      const fixture = create();
      const page = internals(fixture);

      page.identification.patchValue({ name: 'Acme gloves, large' });
      page.saveIdentification();

      expect(sentRequest()).toEqual({
        id: 'item-1',
        name: 'Acme gloves, large',
        categoryId: 'cat-1',
        baseUomId: 'uom-1',
        arabicName: 'قفازات',
        description: 'Nitrile, powder free',
        barcode: '5012345678900',
        gtin: '05012345678900',
        udiDeviceIdentifier: 'UDI-1',
        udiIssuingAgency: 'Gs1',
        lotTrackingRequired: true,
        expiryTrackingRequired: true,
        serialTrackingRequired: false,
        manufacturerId: 'man-7',
        type: 'Consumable',
        minQuantity: 12,
        unitsPerCarton: 24,
      });
    });

    it('keeps the manufacturer the old form wiped', () => {
      const fixture = create();
      const page = internals(fixture);

      page.identification.patchValue({ name: 'Renamed' });
      page.saveIdentification();

      expect(sentRequest().manufacturerId).toBe('man-7');
    });

    it('keeps the identifiers and packaging it does not render', () => {
      const fixture = create();
      const page = internals(fixture);

      page.identification.patchValue({ name: 'Renamed' });
      page.saveIdentification();

      const sent = sentRequest();
      expect(sent.gtin).toBe('05012345678900');
      expect(sent.udiDeviceIdentifier).toBe('UDI-1');
      expect(sent.unitsPerCarton).toBe(24);
      expect(sent.minQuantity).toBe(12);
    });

    it('sends a cleared optional field as null rather than an empty string', () => {
      const fixture = create();
      const page = internals(fixture);

      page.identification.patchValue({ description: '' });
      page.saveIdentification();

      expect(sentRequest().description).toBeNull();
    });

    it('reports a failure against the section and stops saving', () => {
      service.update.mockReturnValue(throwError(() => new Error('nope')));
      const fixture = create();
      const page = internals(fixture);

      page.identification.patchValue({ name: 'Renamed' });
      page.saveIdentification();

      expect(page.identificationError()).toBe('items.form.saveError');
      expect(page.savingIdentification()).toBe(false);
    });

    it('tells the page to re-read the item once the save lands', () => {
      const fixture = create();
      const page = internals(fixture);
      const saved = jest.fn();
      fixture.componentInstance.saved.subscribe(saved);

      page.identification.patchValue({ name: 'Renamed' });
      page.saveIdentification();

      expect(saved).toHaveBeenCalledTimes(1);
    });
  });

  describe('saving the tracking section', () => {
    it('sends the whole item with only the tracking flags changed', () => {
      const fixture = create();
      const page = internals(fixture);

      page.tracking.patchValue({ serialTrackingRequired: true });
      page.saveTracking();

      const sent = sentRequest();
      expect(sent.serialTrackingRequired).toBe(true);
      expect(sent.lotTrackingRequired).toBe(true);
      expect(sent.name).toBe('Acme gloves');
      expect(sent.manufacturerId).toBe('man-7');
    });
  });
});
