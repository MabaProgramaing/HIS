import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ControlledDiscrepancy,
  ControlledDiscrepancyStatus,
  ControlledReconciliation,
  ControlledRegister,
  RecordReconciliationRequest,
} from './controlled.models';

@Injectable({ providedIn: 'root' })
export class ControlledDrugService {
  private readonly apiClient = inject(ApiClient);

  register(
    pharmacyLocationId: string,
    medicationProductId: string,
    periodStart: string,
    periodEnd: string,
    stockLotId: string | null = null,
  ): Observable<ControlledRegister> {
    return this.apiClient.get<ControlledRegister>('/pharmacy/controlled/register', {
      pharmacyLocationId,
      medicationProductId,
      periodStart,
      periodEnd,
      stockLotId: stockLotId ?? undefined,
    });
  }

  reconciliations(
    options: { pharmacyLocationId?: string; medicationProductId?: string } = {},
  ): Observable<ControlledReconciliation[]> {
    return this.apiClient.get<ControlledReconciliation[]>('/pharmacy/controlled/reconciliations', {
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      medicationProductId: options.medicationProductId ?? undefined,
      limit: 100,
    });
  }

  recordReconciliation(request: RecordReconciliationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/controlled/reconciliations', request, idempotencyKey);
  }

  closeReconciliation(id: string): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/controlled/reconciliations/${id}/close`, {});
  }

  discrepancies(options: { status?: ControlledDiscrepancyStatus; openOnly?: boolean } = {}): Observable<ControlledDiscrepancy[]> {
    return this.apiClient.get<ControlledDiscrepancy[]>('/pharmacy/controlled/discrepancies', {
      status: options.status ?? undefined,
      openOnly: options.openOnly ?? false,
      limit: 100,
    });
  }

  assignOwner(id: string, ownerUserId: string): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/controlled/discrepancies/${id}/owner`, { ownerUserId });
  }

  escalate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/controlled/discrepancies/${id}/escalate`, {});
  }

  resolve(
    id: string,
    resolutionReasonItemId: string,
    findings: string,
    evidenceReference: string | null,
  ): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/controlled/discrepancies/${id}/resolve`, {
      resolutionReasonItemId,
      findings,
      evidenceReference,
    });
  }
}
