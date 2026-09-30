import { Injectable, inject } from '@angular/core';
import { ApiClient, AvailabilityAlternative, AvailabilityLot, AvailabilityPanelLabels, AvailabilityQuantities } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';

/** One pharmacy location's view of a drug item, as the pharmacy module reports it (HIS-072). */
export interface PharmacyItemAvailability {
  pharmacyLocationId: string;
  locationCode: string;
  locationNameEn: string;
  warehouseId: string;
  asOf: string;
  products: {
    medicationProductId: string;
    brandNameEn: string;
    brandNameAr: string | null;
    medicationGenericName: string;
    stockUnitName: string;
    dispensingUnitName: string | null;
    quantities: AvailabilityQuantities;
    eligibleLots: {
      stockLotId: string;
      lotNumber: string;
      expiryDate: string | null;
      manufacturerName: string | null;
      availableQuantity: number;
      availableDispensingUnits: number;
      isFefoSuggestion: boolean;
      isNearExpiry: boolean;
    }[];
    alternativeLocations: {
      pharmacyLocationId: string;
      locationNameEn: string;
      locationNameAr: string | null;
      availableQuantity: number;
      availableDispensingUnits: number;
    }[];
  }[];
}

/**
 * Item 360's window onto the pharmacy (HIS-072): for a drug item, what each pharmacy location can
 * dispense right now, read from the pharmacy module's availability endpoint. Only called when the
 * user holds the pharmacy stock permission; an item that is not a medication never asks.
 */
@Injectable({ providedIn: 'root' })
export class PharmacyAvailabilityService {
  private readonly apiClient = inject(ApiClient);
  private readonly translate = inject(TranslateService);

  forItem(itemId: string): Observable<PharmacyItemAvailability[]> {
    return this.apiClient.get<PharmacyItemAvailability[]>(`/pharmacy/stock/items/${itemId}/availability`);
  }

  toLots(product: PharmacyItemAvailability['products'][number]): AvailabilityLot[] {
    return product.eligibleLots.map((lot) => ({
      id: lot.stockLotId,
      lotNumber: lot.lotNumber,
      expiryDate: lot.expiryDate,
      manufacturerName: lot.manufacturerName,
      quantity: lot.availableQuantity,
      dispensingQuantity: lot.availableDispensingUnits,
      isFefoSuggestion: lot.isFefoSuggestion,
      isNearExpiry: lot.isNearExpiry,
    }));
  }

  toAlternatives(product: PharmacyItemAvailability['products'][number]): AvailabilityAlternative[] {
    return product.alternativeLocations.map((a) => ({
      id: a.pharmacyLocationId,
      name: a.locationNameEn,
      quantity: a.availableQuantity,
      dispensingQuantity: a.availableDispensingUnits,
    }));
  }

  panelLabels(): AvailabilityPanelLabels {
    const t = (key: string) => this.translate.instant(`item360.pharmacy.panel.${key}`);
    return {
      available: t('available'),
      reserved: t('reserved'),
      quarantined: t('quarantined'),
      damaged: t('damaged'),
      expired: t('expired'),
      inTransit: t('inTransit'),
      lots: t('lots'),
      lot: t('lot'),
      expiry: t('expiry'),
      manufacturer: t('manufacturer'),
      quantity: t('quantity'),
      fefo: t('fefo'),
      nearExpiry: t('nearExpiry'),
      noLots: t('noLots'),
      alternatives: t('alternatives'),
      noAlternatives: t('noAlternatives'),
      asOf: t('asOf'),
      reservedFor: t('reservedFor'),
    };
  }
}
