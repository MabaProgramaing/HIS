import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CloseOffboardingCaseRequest,
  CreateOffboardingCaseRequest,
  FinalSettlementResult,
  OffboardingCase,
  OffboardingClearance,
} from './offboarding-cases.models';

@Injectable({ providedIn: 'root' })
export class OffboardingCaseService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: number | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<OffboardingCase>> {
    return this.apiClient.get<OffsetPagedResponse<OffboardingCase>>('/hr/offboarding-cases', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<OffboardingCase> {
    return this.apiClient.get<OffboardingCase>(`/hr/offboarding-cases/${id}`);
  }

  create(request: CreateOffboardingCaseRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/offboarding-cases', request, idempotencyKey);
  }

  acknowledge(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/offboarding-cases/${id}/acknowledge`, {});
  }

  completeHrReview(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/offboarding-cases/${id}/hr-review`, {});
  }

  recordExitInterview(id: string, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/offboarding-cases/${id}/exit-interview`, { notes });
  }

  recordKnowledgeTransfer(id: string, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/offboarding-cases/${id}/knowledge-transfer`, { notes });
  }

  markExperienceCertificateIssued(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/offboarding-cases/${id}/experience-certificate`, {});
  }

  startClearance(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/offboarding-cases/${id}/start-clearance`, {});
  }

  listClearances(id: string): Observable<OffboardingClearance[]> {
    return this.apiClient.get<OffboardingClearance[]>(`/hr/offboarding-cases/${id}/clearances`);
  }

  completeClearance(clearanceId: string, completedBy: string, notes: string | null, acknowledgeOutstandingBalance: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/offboarding-cases/clearances/${clearanceId}/complete`, {
      completedBy,
      notes,
      acknowledgeOutstandingBalance,
    });
  }

  waiveClearance(clearanceId: string, waivedBy: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/offboarding-cases/clearances/${clearanceId}/waive`, { waivedBy, reason });
  }

  completeClearanceStage(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/offboarding-cases/${id}/complete-clearance-stage`, {});
  }

  getFinalSettlementPreview(id: string): Observable<FinalSettlementResult> {
    return this.apiClient.get<FinalSettlementResult>(`/hr/offboarding-cases/${id}/final-settlement-preview`);
  }

  calculateFinalSettlement(id: string): Observable<FinalSettlementResult> {
    return this.apiClient.post<FinalSettlementResult>(`/hr/offboarding-cases/${id}/calculate-final-settlement`, {});
  }

  close(id: string, request: CloseOffboardingCaseRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/offboarding-cases/${id}/close`, request);
  }
}
