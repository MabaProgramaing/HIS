import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CycleFillManifest,
  CycleFillProposal,
  Dispense,
  DispenseIssueDiscrepancy,
  DispenseLabelSheet,
  DispenseReversal,
  ExecuteCycleFillRequest,
  WardSummary,
  DispensableLot,
  LotSelectionPolicy,
  LotSuggestions,
  ReservationPolicy,
  FinalizeDispenseRequest,
  Intervention,
  InterventionOutcome,
  InterventionStatistics,
  RecordInterventionRequest,
  OrderFulfilmentReconciliation,
  PharmacyReturn,
  PharmacyStaffMember,
  ReverseDispenseRequest,
  RecordReturnRequest,
  ReturnableLine,
  ReturnEligibilityPolicy,
  VerificationResult,
  OrderPriority,
  PharmacyOrderStatus,
  PharmacyOrderVersion,
  PharmacyQueueItem,
  QueueBoard,
  QueueBoardActionResult,
  QueueStage,
  PharmacyVerification,
  PrescriberClarification,
  VerificationContext,
  VerificationIssueType,
  VerifyOrderRequest,
} from './queue.models';

@Injectable({ providedIn: 'root' })
export class QueueService {
  private readonly apiClient = inject(ApiClient);

  queue(
    options: {
      status?: PharmacyOrderStatus;
      priority?: OrderPriority;
      pharmacyLocationId?: string;
      patientId?: string;
      unresolvedMedicationOnly?: boolean;
      awaitingVerificationOnly?: boolean;
      search?: string | null;
      limit?: number;
    } = {},
  ): Observable<PharmacyQueueItem[]> {
    return this.apiClient.get<PharmacyQueueItem[]>('/pharmacy/orders', {
      status: options.status ?? undefined,
      priority: options.priority ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      patientId: options.patientId ?? undefined,
      unresolvedMedicationOnly: options.unresolvedMedicationOnly ?? false,
      awaitingVerificationOnly: options.awaitingVerificationOnly ?? false,
      search: options.search ?? undefined,
      limit: options.limit ?? 200,
    });
  }

  /** The dispensing pipeline as five columns with true counts and SLA state (HIS-062). */
  board(options: { pharmacyLocationId?: string | null; search?: string | null; cardsPerStage?: number } = {}): Observable<QueueBoard> {
    return this.apiClient.get<QueueBoard>('/pharmacy/orders/board', {
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      search: options.search || undefined,
      cardsPerStage: options.cardsPerStage ?? 50,
    });
  }

  /** A card (or a selection) dropped in another column; refused per order where the state machine or a decision says no. */
  moveOrders(pharmacyOrderIds: string[], targetStage: QueueStage): Observable<QueueBoardActionResult> {
    return this.apiClient.post<QueueBoardActionResult>('/pharmacy/orders/board/move', { pharmacyOrderIds, targetStage });
  }

  /** Verify a selection: only what has nothing in its safety context to read; the rest go to the review screen. */
  bulkVerify(pharmacyOrderIds: string[]): Observable<QueueBoardActionResult> {
    return this.apiClient.post<QueueBoardActionResult>('/pharmacy/orders/board/verify', { pharmacyOrderIds });
  }

  get(id: string): Observable<PharmacyQueueItem> {
    return this.apiClient.get<PharmacyQueueItem>(`/pharmacy/orders/${id}`);
  }

  /**
   * Every version of this clinical order, oldest first, with what changed between each pair
   * (spec §15; HIS-082). Takes any version's id, including a superseded one.
   */
  versions(id: string): Observable<PharmacyOrderVersion[]> {
    return this.apiClient.get<PharmacyOrderVersion[]>(`/pharmacy/orders/${id}/versions`);
  }

  resolveMedication(id: string, medicationConceptId: string): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/orders/${id}/medication`, { medicationConceptId });
  }

  assignLocation(id: string, pharmacyLocationId: string): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/orders/${id}/location`, { pharmacyLocationId });
  }

  setPriority(id: string, priority: OrderPriority): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/orders/${id}/priority`, { priority });
  }

  verificationContext(pharmacyOrderId: string): Observable<VerificationContext> {
    return this.apiClient.get<VerificationContext>(`/pharmacy/verification/orders/${pharmacyOrderId}/context`);
  }

  verificationHistory(pharmacyOrderId: string): Observable<PharmacyVerification[]> {
    return this.apiClient.get<PharmacyVerification[]>(`/pharmacy/verification/orders/${pharmacyOrderId}`);
  }

  verify(request: VerifyOrderRequest, idempotencyKey: string): Observable<VerificationResult> {
    return this.apiClient.post<VerificationResult>('/pharmacy/verification', request, idempotencyKey);
  }

  raiseClarification(
    pharmacyOrderId: string,
    issueType: VerificationIssueType,
    question: string,
    idempotencyKey: string,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(
      '/pharmacy/verification/clarifications',
      { pharmacyOrderId, issueType, question },
      idempotencyKey,
    );
  }

  answerClarification(id: string, response: string): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/verification/clarifications/${id}/answer`, { response });
  }

  openClarifications(pharmacyOrderId?: string): Observable<PrescriberClarification[]> {
    return this.apiClient.get<PrescriberClarification[]>('/pharmacy/verification/clarifications', {
      pharmacyOrderId: pharmacyOrderId ?? undefined,
    });
  }

  dispensableLots(medicationProductId: string, pharmacyLocationId: string): Observable<DispensableLot[]> {
    return this.apiClient.get<DispensableLot[]>('/pharmacy/dispenses/lots', { medicationProductId, pharmacyLocationId });
  }

  /** The candidate lots with the policy applied -- the same evaluation the dispense enforces (spec §10). */
  suggestLots(medicationProductId: string, pharmacyLocationId: string, pharmacyOrderId: string | null = null): Observable<LotSuggestions> {
    return this.apiClient.get<LotSuggestions>('/pharmacy/dispenses/lots/suggest', {
      medicationProductId,
      pharmacyLocationId,
      pharmacyOrderId: pharmacyOrderId ?? undefined,
    });
  }

  lotSelectionPolicy(facilityId: string | null = null): Observable<LotSelectionPolicy> {
    return this.apiClient.get<LotSelectionPolicy>('/pharmacy/dispenses/lot-selection-policy', { facilityId: facilityId ?? undefined });
  }

  saveLotSelectionPolicy(policy: Omit<LotSelectionPolicy, 'id' | 'source'>): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/dispenses/lot-selection-policy', policy);
  }

  reservationPolicy(facilityId: string | null = null): Observable<ReservationPolicy> {
    return this.apiClient.get<ReservationPolicy>('/pharmacy/dispenses/reservation-policy', { facilityId: facilityId ?? undefined });
  }

  saveReservationPolicy(policy: Omit<ReservationPolicy, 'id' | 'source'>): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/dispenses/reservation-policy', policy);
  }

  dispenses(options: { pharmacyOrderId?: string; patientId?: string; limit?: number } = {}): Observable<Dispense[]> {
    return this.apiClient.get<Dispense[]>('/pharmacy/dispenses', {
      pharmacyOrderId: options.pharmacyOrderId ?? undefined,
      patientId: options.patientId ?? undefined,
      limit: options.limit ?? 100,
    });
  }

  dispense(id: string): Observable<Dispense> {
    return this.apiClient.get<Dispense>(`/pharmacy/dispenses/${id}`);
  }

  /** Render-ready labels for a dispense (HIS-053): every line, or only `lineIds`; the default template, or `templateId`. */
  dispenseLabels(dispenseId: string, lineIds: readonly string[] = [], templateId: string | null = null): Observable<DispenseLabelSheet> {
    return this.apiClient.get<DispenseLabelSheet>(`/pharmacy/dispenses/${dispenseId}/labels`, {
      lines: lineIds.length > 0 ? [...lineIds] : undefined,
      templateId: templateId ?? undefined,
    });
  }

  /** The wards a cycle fill can be proposed for (the ADT ward list). */
  wards(): Observable<WardSummary[]> {
    return this.apiClient.get<WardSummary[]>('/emr/adt/wards', { includeInactive: false });
  }

  /** Doses due on a ward in the window, less what the ward holds (HIS-054). */
  cycleFillProposal(wardId: string, pharmacyLocationId: string, windowHours: number): Observable<CycleFillProposal> {
    return this.apiClient.get<CycleFillProposal>('/pharmacy/cycle-fill/proposal', { wardId, pharmacyLocationId, windowHours });
  }

  /** Fills the accepted lines as one batch; the same proposal executed again returns its existing fills. */
  executeCycleFill(request: ExecuteCycleFillRequest, idempotencyKey: string): Observable<CycleFillManifest> {
    return this.apiClient.post<CycleFillManifest>('/pharmacy/cycle-fill', request, idempotencyKey);
  }

  finalizeDispense(request: FinalizeDispenseRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/dispenses', request, idempotencyKey);
  }

  /** Sends the unissued lines of a StockIssuePending dispense to Inventory again under the same keys (HIS-075). */
  retryStockIssue(dispenseId: string): Observable<Dispense> {
    return this.apiClient.post<Dispense>(`/pharmacy/dispenses/${dispenseId}/retry-stock-issue`, {});
  }

  /** Dispensed-versus-issued reconciliation (spec §8.1; HIS-075). */
  issueReconciliation(options: { from?: string | null; to?: string | null; pharmacyLocationId?: string | null; limit?: number } = {}): Observable<DispenseIssueDiscrepancy[]> {
    return this.apiClient.get<DispenseIssueDiscrepancy[]>('/pharmacy/dispenses/issue-reconciliation', {
      from: options.from ?? undefined,
      to: options.to ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      limit: options.limit ?? undefined,
    });
  }

  markDelivered(dispenseId: string, receivedByUserId: string, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/fulfilment/dispenses/${dispenseId}/delivered`, {
      receivedByUserId,
      notes,
    });
  }

  /** Reverse a finalized dispense as a correction (HIS-056): stock back on the same lot, charge credited, register entry witnessed. */
  reverseDispense(dispenseId: string, request: ReverseDispenseRequest): Observable<DispenseReversal> {
    return this.apiClient.post<DispenseReversal>(`/pharmacy/dispenses/${dispenseId}/reverse`, request);
  }

  returnableLines(dispenseId: string): Observable<ReturnableLine[]> {
    return this.apiClient.get<ReturnableLine[]>(`/pharmacy/returns/returnable/${dispenseId}`);
  }

  returns(options: { dispenseId?: string; patientId?: string } = {}): Observable<PharmacyReturn[]> {
    return this.apiClient.get<PharmacyReturn[]>('/pharmacy/returns', {
      dispenseId: options.dispenseId ?? undefined,
      patientId: options.patientId ?? undefined,
      limit: 100,
    });
  }

  recordReturn(request: RecordReturnRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/returns', request, idempotencyKey);
  }

  /**
   * The return-eligibility policy (spec §28; HIS-093). Its query and command have existed since
   * HIS-093 and had no controller route until HIS-107, so the rule that decides whether a dose can
   * go back on the shelf was settable only by writing to the database.
   */
  returnEligibilityPolicy(facilityId: string | null = null): Observable<ReturnEligibilityPolicy> {
    return this.apiClient.get<ReturnEligibilityPolicy>('/pharmacy/returns/policy', {
      facilityId: facilityId ?? undefined,
    });
  }

  saveReturnEligibilityPolicy(
    policy: Omit<ReturnEligibilityPolicy, 'id' | 'scopeSource'>,
  ): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/returns/policy', policy);
  }

  fulfilment(pharmacyOrderId: string): Observable<OrderFulfilmentReconciliation> {
    return this.apiClient.get<OrderFulfilmentReconciliation>(`/pharmacy/fulfilment/orders/${pharmacyOrderId}`);
  }

  interventions(options: { patientId?: string; pharmacyOrderId?: string; pendingOnly?: boolean } = {}): Observable<Intervention[]> {
    return this.apiClient.get<Intervention[]>('/pharmacy/interventions', {
      patientId: options.patientId ?? undefined,
      pharmacyOrderId: options.pharmacyOrderId ?? undefined,
      pendingOnly: options.pendingOnly ?? false,
      limit: 200,
    });
  }

  interventionStatistics(): Observable<InterventionStatistics> {
    return this.apiClient.get<InterventionStatistics>('/pharmacy/interventions/statistics');
  }

  recordIntervention(request: RecordInterventionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/interventions', request, idempotencyKey);
  }

  recordInterventionOutcome(id: string, outcome: InterventionOutcome, prescriberResponse: string | null): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/interventions/${id}/outcome`, { outcome, prescriberResponse });
  }

  searchStaff(search: string | null): Observable<PharmacyStaffMember[]> {
    return this.apiClient.get<PharmacyStaffMember[]>('/pharmacy/reference/staff', {
      search: search ?? undefined,
      limit: 20,
    });
  }
}
