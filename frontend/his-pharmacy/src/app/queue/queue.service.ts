import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  Dispense,
  DispensableLot,
  FinalizeDispenseRequest,
  OrderPriority,
  PharmacyOrderStatus,
  PharmacyQueueItem,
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

  get(id: string): Observable<PharmacyQueueItem> {
    return this.apiClient.get<PharmacyQueueItem>(`/pharmacy/orders/${id}`);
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

  verify(request: VerifyOrderRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/verification', request, idempotencyKey);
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

  dispenses(options: { pharmacyOrderId?: string; patientId?: string; limit?: number } = {}): Observable<Dispense[]> {
    return this.apiClient.get<Dispense[]>('/pharmacy/dispenses', {
      pharmacyOrderId: options.pharmacyOrderId ?? undefined,
      patientId: options.patientId ?? undefined,
      limit: options.limit ?? 100,
    });
  }

  finalizeDispense(request: FinalizeDispenseRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/dispenses', request, idempotencyKey);
  }
}
