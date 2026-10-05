import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  InterchangeApplication,
  InterchangeEvaluation,
  InterchangeProtocol,
  SaveInterchangeProtocolRequest,
  SaveSubstitutionRuleRequest,
  SubstitutionAcknowledgement,
  SubstitutionRule,
} from './substitution.models';

/**
 * Substitution rules and prescriber acknowledgement (spec §40; HIS-097): when a pharmacist may give
 * something else, and the record of the prescriber agreeing where the rule says they must.
 */
@Injectable({ providedIn: 'root' })
export class SubstitutionService {
  private readonly apiClient = inject(ApiClient);

  rules(facilityId: string | null = null, activeOnly = true): Observable<SubstitutionRule[]> {
    return this.apiClient.get<SubstitutionRule[]>('/pharmacy/substitution/rules', {
      facilityId: facilityId ?? undefined,
      activeOnly,
    });
  }

  saveRule(request: SaveSubstitutionRuleRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/substitution/rules', request);
  }

  withdrawRule(id: string): Observable<void> {
    return this.apiClient.delete<void>(`/pharmacy/substitution/rules/${id}`);
  }

  acknowledgements(pharmacyOrderId: string | null = null, pendingOnly = true): Observable<SubstitutionAcknowledgement[]> {
    return this.apiClient.get<SubstitutionAcknowledgement[]>('/pharmacy/substitution/acknowledgements', {
      pharmacyOrderId: pharmacyOrderId ?? undefined,
      pendingOnly,
    });
  }

  request(
    pharmacyOrderId: string,
    proposedConceptId: string,
    reasonItemId: string | null = null,
    question: string | null = null,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/substitution/acknowledgements', {
      pharmacyOrderId,
      proposedConceptId,
      reasonItemId,
      question,
    });
  }

  decide(id: string, acknowledged: boolean, note: string | null = null): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/substitution/acknowledgements/${id}/decision`, {
      acknowledged,
      note,
    });
  }

  // ---- Therapeutic interchange (spec §40) ----

  interchangeProtocols(medicationConceptId: string): Observable<InterchangeProtocol[]> {
    return this.apiClient.get<InterchangeProtocol[]>(`/pharmacy/substitution/interchange/protocols/${medicationConceptId}`);
  }

  saveInterchangeProtocol(request: SaveInterchangeProtocolRequest): Observable<void> {
    return this.apiClient.put<void>('/pharmacy/substitution/interchange/protocols', request);
  }

  evaluateInterchange(pharmacyOrderId: string, alternativeConceptId: string): Observable<InterchangeEvaluation> {
    return this.apiClient.get<InterchangeEvaluation>(`/pharmacy/substitution/interchange/orders/${pharmacyOrderId}/evaluate`, {
      alternativeConceptId,
    });
  }

  applyInterchange(
    pharmacyOrderId: string,
    alternativeConceptId: string,
    reasonItemId: string | null,
    outsideProtocolReason: string | null,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/substitution/interchange/orders/${pharmacyOrderId}/apply`, {
      alternativeConceptId,
      reasonItemId,
      outsideProtocolReason,
    });
  }

  orderInterchanges(pharmacyOrderId: string): Observable<InterchangeApplication[]> {
    return this.apiClient.get<InterchangeApplication[]>(`/pharmacy/substitution/interchange/orders/${pharmacyOrderId}`);
  }
}
