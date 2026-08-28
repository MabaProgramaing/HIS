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
  | 'reason-pharmacy-return'
  | 'reason-controlled-discrepancy';

@Injectable({ providedIn: 'root' })
export class PharmacyReferenceService {
  private readonly apiClient = inject(ApiClient);

  lookup(catalog: PharmacyLookupCatalog, search: string | null = null, limit = 20): Observable<PharmacyLookupItem[]> {
    return this.apiClient.get<PharmacyLookupItem[]>(`/pharmacy/reference/lookup/${catalog}`, {
      search: search ?? undefined,
      limit,
    });
  }
}
