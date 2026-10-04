import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { PharmacyAvailabilityComponent } from './availability.component';
import { EligibleLotAvailability, PharmacyAvailability, ProductAvailability } from './stock.models';
import { PharmacyStockService } from './stock.service';

const lot: EligibleLotAvailability = {
  stockLotId: 'lot-1',
  lotNumber: 'LOT-1',
  expiryDate: '2026-07-31',
  manufacturerId: null,
  manufacturerName: 'Acme',
  availableQuantity: 3,
  availableDispensingUnits: 30,
  isFefoSuggestion: true,
  isNearExpiry: true,
};

function product(id: string, isPreferred: boolean): ProductAvailability {
  return {
    medicationProductId: id,
    productCode: id.toUpperCase(),
    brandNameEn: id,
    brandNameAr: null,
    medicationConceptId: 'c-1',
    medicationCode: 'AMOX-500',
    medicationGenericName: 'Amoxicillin',
    inventoryItemId: 'item-' + id,
    inventoryItemCode: 'DRUG',
    stockUnitOfMeasureId: 'box',
    stockUnitName: 'Box',
    dispensingUnitOfMeasureId: 'tab',
    dispensingUnitName: 'Tablet',
    quantities: { available: 3, reserved: 0, quarantined: 1, damaged: 0, expired: 0, inTransit: 2 },
    availableDispensingUnits: 30,
    isPreferred,
    eligibleLots: [lot],
    alternativeLocations: [{ pharmacyLocationId: 'loc-b', locationCode: 'B', locationNameEn: 'Inpatient B', locationNameAr: null, warehouseId: 'wh-b', availableQuantity: 5, availableDispensingUnits: 50 }],
  };
}

const availability: PharmacyAvailability = {
  pharmacyLocationId: 'loc-a',
  locationCode: 'A',
  locationNameEn: 'Outpatient A',
  warehouseId: 'wh-a',
  asOf: '2026-06-01T08:00:00Z',
  products: [product('brand', true), product('generic', false)],
};

type Internals = {
  products: () => ProductAvailability[];
  active: () => ProductAvailability | null;
  lots: () => { id: string }[];
  alternatives: () => { name: string; quantity: number }[];
  error: () => boolean;
  activeProductId: { set: (id: string) => void };
};

/** HIS-072: the pharmacy panel asks for one location's stock, shows the preferred product first and never edits anything. */
describe('PharmacyAvailabilityComponent (HIS-072)', () => {
  const service = { availability: jest.fn(), panelLabels: () => ({}) };

  function create(inputs: Record<string, unknown>) {
    TestBed.configureTestingModule({
      imports: [PharmacyAvailabilityComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: PharmacyStockService, useValue: service },
        { provide: TranslateService, useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) } },
      ],
    }).overrideComponent(PharmacyAvailabilityComponent, { set: { template: '', imports: [] } });
    const fixture = TestBed.createComponent(PharmacyAvailabilityComponent);
    for (const [key, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(key, value);
    }
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    service.availability.mockReset().mockReturnValue(of(availability));
  });

  it('fetches the location and medication it is given and shows the preferred product first', () => {
    const fixture = create({ locationId: 'loc-a', conceptId: 'c-1' });
    const panel = fixture.componentInstance as unknown as Internals;

    expect(service.availability).toHaveBeenCalledWith('loc-a', { conceptId: 'c-1', productId: undefined });
    expect(panel.products().length).toBe(2);
    expect(panel.active()?.medicationProductId).toBe('brand');
    expect(panel.lots().map((l) => l.id)).toEqual(['lot-1']);
    expect(panel.alternatives()).toEqual([{ id: 'loc-b', name: 'Inpatient B', quantity: 5, dispensingQuantity: 50 }]);
  });

  it('hands the lot back when one is picked and switches products on request', () => {
    const fixture = create({ locationId: 'loc-a', productId: 'brand', selectable: true });
    const panel = fixture.componentInstance as unknown as Internals;
    const picked: EligibleLotAvailability[] = [];
    fixture.componentInstance.lotSelected.subscribe((l) => picked.push(l));

    (fixture.componentInstance as unknown as { onLotSelected: (l: { id: string }) => void }).onLotSelected({ id: 'lot-1' });
    expect(picked.map((l) => l.stockLotId)).toEqual(['lot-1']);

    panel.activeProductId.set('generic');
    expect(panel.active()?.medicationProductId).toBe('generic');
  });

  it('asks nothing without a location or a medication, and reports a failed read', () => {
    create({ locationId: '', conceptId: 'c-1' });
    expect(service.availability).not.toHaveBeenCalled();

    TestBed.resetTestingModule();
    service.availability.mockReturnValue(throwError(() => new Error('boom')));
    const fixture = create({ locationId: 'loc-a', conceptId: 'c-1' });
    expect((fixture.componentInstance as unknown as Internals).error()).toBe(true);
  });
});
