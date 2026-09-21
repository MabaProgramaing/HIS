import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AllergyClarification, CdsRule, SaveCdsRuleRequest, VerificationRuleEvaluation } from './cds.models';

/**
 * Governed clinical decision support (spec §17, §19; HIS-087): how loudly each kind of finding is
 * shown here, which rules judged a given signature, and pharmacy's request for a prescriber to
 * confirm or correct a recorded allergy.
 */
@Injectable({ providedIn: 'root' })
export class CdsService {
  private readonly apiClient = inject(ApiClient);

  rules(facilityId: string | null = null): Observable<CdsRule[]> {
    return this.apiClient.get<CdsRule[]>('/pharmacy/cds/rules', { facilityId: facilityId ?? undefined });
  }

  saveRule(request: SaveCdsRuleRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/cds/rules', request);
  }

  ruleEvaluations(pharmacyVerificationId: string): Observable<VerificationRuleEvaluation[]> {
    return this.apiClient.get<VerificationRuleEvaluation[]>(
      `/pharmacy/cds/verifications/${pharmacyVerificationId}/rule-evaluations`);
  }

  requestAllergyClarification(pharmacyOrderId: string, allergyId: string, question?: string | null): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/cds/allergy-clarifications', {
      pharmacyOrderId,
      allergyId,
      question,
    });
  }

  allergyClarifications(pharmacyOrderId: string): Observable<AllergyClarification[]> {
    return this.apiClient.get<AllergyClarification[]>(`/pharmacy/cds/allergy-clarifications/${pharmacyOrderId}`);
  }
}
