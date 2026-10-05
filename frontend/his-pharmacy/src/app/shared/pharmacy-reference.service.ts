import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export interface PharmacyLookupItem {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
}

/**
 * The catalogs the pharmacy lookup endpoint serves. Typed as a union rather than a bare string so a
 * typo in a catalog code is a compile error instead of a runtime 404 on a form field.
 */
export type PharmacyLookupCatalog =
  | 'dose-form'
  | 'route'
  | 'dose-unit'
  | 'frequency'
  | 'therapeutic-class'
  | 'storage-condition'
  | 'controlled-category'
  | 'lasa-group'
  | 'pregnancy-category'
  | 'patient-type'
  | 'medication-ingredient'
  | 'specialty'
  | 'reason-alert-override'
  | 'reason-cancellation'
  | 'reason-pharmacy-waste'
  | 'controlled-destruction-method'
  | 'reason-pharmacy-return'
  | 'reason-controlled-discrepancy'
  | 'reason-preparation-rejection'
  | 'reason-acceptance-rejection'
  | 'preparation-safety-check'
  | 'oncology-dose-deviation'
  | 'bsa-formula'
  | 'nutrition-component-type'
  | 'reason-medication-shortage'
  | 'reason-medication-substitution'
  | 'reason-lot-override'
  | 'reason-counseling-not-given'
  | 'counseling-topic'
  | 'antimicrobial-indication'
  | 'reason-antimicrobial-stop'
  | 'reason-reconciliation-change'
  | 'identification-type'
  | 'patient-relationship'
  | 'reason-break-glass'
  | 'reason-label-reprint';

/** An Inventory unit of measure, for the quantities a compounding formula is written in. */
export interface PharmacyUnitOfMeasure {
  id: string;
  code: string;
  name: string;
  nameAr: string | null;
}

/** An active facility, for "preferred product at this facility" on the product form (spec §5.2). */
export interface PharmacyFacility {
  id: string;
  code: string;
  name: string;
  nameAr: string | null;
}

@Injectable({ providedIn: 'root' })
export class PharmacyReferenceService {
  private readonly apiClient = inject(ApiClient);

  lookup(catalog: PharmacyLookupCatalog, search: string | null = null, limit = 20): Observable<PharmacyLookupItem[]> {
    return this.apiClient.get<PharmacyLookupItem[]>(`/pharmacy/reference/lookup/${catalog}`, {
      search: search ?? undefined,
      limit,
    });
  }

  facilities(search: string | null = null, limit = 20): Observable<PharmacyFacility[]> {
    return this.apiClient.get<PharmacyFacility[]>('/pharmacy/reference/facilities', {
      search: search ?? undefined,
      limit,
    });
  }

  unitsOfMeasure(search: string | null = null, limit = 20): Observable<PharmacyUnitOfMeasure[]> {
    return this.apiClient.get<PharmacyUnitOfMeasure[]>('/pharmacy/reference/units-of-measure', {
      search: search ?? undefined,
      limit,
    });
  }
}
