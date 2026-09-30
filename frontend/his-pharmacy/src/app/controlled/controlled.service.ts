import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CollectForDestructionRequest,
  ControlledAccessKind,
  ControlledAccessRecord,
  ControlledAuthorization,
  ControlledDestruction,
  ControlledDestructionStatus,
  ControlledDiscrepancy,
  ControlledDiscrepancyStatus,
  ControlledReconciliation,
  ControlledRegister,
  ControlledPeriodStatement,
  ControlledRegisterExport,
  ControlledStatementExport,
  GrantControlledAuthorizationRequest,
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

  // ---- Custody completion (spec §22, §47; HIS-090) ---------------------------------------------

  authorizations(pharmacyLocationId: string | null = null, activeOnly = true): Observable<ControlledAuthorization[]> {
    return this.apiClient.get<ControlledAuthorization[]>('/pharmacy/controlled/authorizations', {
      pharmacyLocationId: pharmacyLocationId ?? undefined,
      activeOnly,
    });
  }

  grantAuthorization(request: GrantControlledAuthorizationRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/controlled/authorizations', request);
  }

  withdrawAuthorization(id: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/controlled/authorizations/${id}/withdraw`, {});
  }

  destructions(
    pharmacyLocationId: string | null = null,
    status: ControlledDestructionStatus | null = null,
  ): Observable<ControlledDestruction[]> {
    return this.apiClient.get<ControlledDestruction[]>('/pharmacy/controlled/destructions', {
      pharmacyLocationId: pharmacyLocationId ?? undefined,
      status: status ?? undefined,
    });
  }

  collectForDestruction(request: CollectForDestructionRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/controlled/destructions', request);
  }

  holdForDestruction(id: string, destructionStoreReference: string | null): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/controlled/destructions/${id}/hold`, {
      destructionStoreReference,
    });
  }

  destroy(
    id: string,
    witnessUserId: string,
    methodItemId: string | null,
    certificateReference: string | null,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/controlled/destructions/${id}/destroy`, {
      witnessUserId,
      methodItemId,
      certificateReference,
    });
  }

  /**
   * The legally required period statement (spec §22; HIS-116). A GET: producing it on screen is not
   * an export, and only an export is recorded.
   */
  periodStatement(
    pharmacyLocationId: string,
    periodStart: string,
    periodEnd: string,
    controlledCategoryItemId: string | null = null,
  ): Observable<ControlledPeriodStatement> {
    return this.apiClient.get<ControlledPeriodStatement>('/pharmacy/controlled/statement', {
      pharmacyLocationId,
      periodStart,
      periodEnd,
      controlledCategoryItemId: controlledCategoryItemId ?? undefined,
    });
  }

  /**
   * Sends the statement out of the building. Records who, what range, what format and a SHA-256 of
   * the content — re-running the same period reproduces the digest.
   */
  exportPeriodStatement(
    pharmacyLocationId: string,
    periodStart: string,
    periodEnd: string,
    controlledCategoryItemId: string | null = null,
    format = 'CSV',
  ): Observable<ControlledStatementExport> {
    return this.apiClient.post<ControlledStatementExport>('/pharmacy/controlled/statement/export', {
      pharmacyLocationId,
      periodStart,
      periodEnd,
      controlledCategoryItemId,
      format,
    });
  }

  /** Exporting is a recorded event, so this is a POST: the audit row is written with the read. */
  exportRegister(
    pharmacyLocationId: string,
    periodStart: string,
    periodEnd: string,
    medicationProductId: string | null = null,
    format = 'CSV',
  ): Observable<ControlledRegisterExport> {
    return this.apiClient.post<ControlledRegisterExport>('/pharmacy/controlled/export', {
      pharmacyLocationId,
      periodStart,
      periodEnd,
      medicationProductId,
      format,
    });
  }

  accessLog(kind: ControlledAccessKind | null = null, patientId: string | null = null): Observable<ControlledAccessRecord[]> {
    return this.apiClient.get<ControlledAccessRecord[]>('/pharmacy/controlled/access-log', {
      kind: kind ?? undefined,
      patientId: patientId ?? undefined,
    });
  }
}
