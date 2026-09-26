import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AlertFatigueReport,
  AllergyClarification,
  CdsDemotionProposal,
  CdsRule,
  CdsRuleKind,
  SaveCdsRuleRequest,
  VerificationRuleEvaluation,
} from './cds.models';
import { VerificationIssueSeverity } from '../queue/queue.models';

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

  // ---- Alert fatigue (spec §17; HIS-123 built these, HIS-168 consumes them) ----------------------

  /**
   * `GET /pharmacy/cds/alert-fatigue` — every rule kind with its fire count, override rate and
   * commonest override reason.
   *
   * `facilityId` is a request, not a guarantee: `FacilityScopeBehavior` corrects it in place for a
   * restricted caller, so asking for another site's numbers cannot return them.
   */
  alertFatigue(
    options: {
      fromDate?: string | null;
      toDate?: string | null;
      facilityId?: string | null;
      overrideRateThreshold?: number | null;
      minimumFires?: number | null;
    } = {},
  ): Observable<AlertFatigueReport> {
    return this.apiClient.get<AlertFatigueReport>('/pharmacy/cds/alert-fatigue', {
      fromDate: options.fromDate ?? undefined,
      toDate: options.toDate ?? undefined,
      facilityId: options.facilityId ?? undefined,
      overrideRateThreshold: options.overrideRateThreshold ?? undefined,
      minimumFires: options.minimumFires ?? undefined,
    });
  }

  /** `GET /pharmacy/cds/demotions` — the proposals and where each one got to. */
  demotions(openOnly = false): Observable<CdsDemotionProposal[]> {
    return this.apiClient.get<CdsDemotionProposal[]>('/pharmacy/cds/demotions', { openOnly });
  }

  /**
   * `POST /pharmacy/cds/demotions` — proposes that a kind be presented more quietly.
   *
   * The evidence is deliberately NOT sent: the server re-measures it, because a proposal whose numbers
   * came from a form is a proposal whose numbers can be typed.
   */
  proposeDemotion(request: {
    kind: CdsRuleKind;
    proposedSeverity: VerificationIssueSeverity;
    proposedInterruptive: boolean;
    fromDate: string | null;
    toDate: string | null;
    facilityId: string | null;
  }): Observable<string> {
    return this.apiClient.post<string>('/pharmacy/cds/demotions', request);
  }

  /**
   * `POST /pharmacy/cds/demotions/{id}/decide` — accepts or declines one.
   *
   * Notes are required by the server for both answers: a decision on a safety rule is recorded with its
   * reason.
   */
  decideDemotion(id: string, accept: boolean, notes: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/cds/demotions/${id}/decide`, { accept, notes });
  }
}
