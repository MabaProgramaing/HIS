import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AssembleKitRequest,
  BreakSealRequest,
  KitTemplate,
  MedicationKit,
  MedicationKitStatus,
  ReconcileKitRequest,
} from './kits.models';

/**
 * Emergency carts and procedure kits (spec §38, §14; HIS-079). Assembling issues real stock;
 * reconciling returns what came back. Nothing here is a pharmacy-side quantity.
 */
@Injectable({ providedIn: 'root' })
export class MedicationKitService {
  private readonly apiClient = inject(ApiClient);

  templates(options: { pharmacyLocationId?: string | null; activeOnly?: boolean } = {}): Observable<KitTemplate[]> {
    return this.apiClient.get<KitTemplate[]>('/pharmacy/kits/templates', {
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      activeOnly: options.activeOnly ?? undefined,
    });
  }

  kits(
    options: {
      templateId?: string | null;
      wardId?: string | null;
      pharmacyLocationId?: string | null;
      status?: MedicationKitStatus | null;
      expiringOnly?: boolean;
    } = {},
  ): Observable<MedicationKit[]> {
    return this.apiClient.get<MedicationKit[]>('/pharmacy/kits', {
      templateId: options.templateId ?? undefined,
      wardId: options.wardId ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      status: options.status ?? undefined,
      expiringOnly: options.expiringOnly ?? undefined,
    });
  }

  assemble(request: AssembleKitRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/kits/assemble', request);
  }

  breakSeal(kitId: string, request: BreakSealRequest): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/kits/${kitId}/break-seal`, request);
  }

  reconcile(kitId: string, request: ReconcileKitRequest): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/kits/${kitId}/reconcile`, request);
  }
}
