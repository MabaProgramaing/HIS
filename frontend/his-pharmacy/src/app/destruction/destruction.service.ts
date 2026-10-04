import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  DestructionBatch,
  DestructionBatchStatus,
  DisposalMethod,
  DisposalReason,
  WasteReport,
} from './destruction.models';

/**
 * Every route under `/pharmacy/destruction` (spec §28; HIS-167).
 *
 * All **seven** of the controller's actions are here, and the count is deliberate: the two that are not
 * part of the create → authorise → destroy spine — the waste report and the certificate — are the two a
 * regulator asks about and therefore the two worth naming explicitly rather than leaving to a later pass.
 */
@Injectable({ providedIn: 'root' })
export class DestructionService {
  private readonly apiClient = inject(ApiClient);

  /** `GET /pharmacy/destruction` — the register. */
  batches(
    options: { pharmacyLocationId?: string | null; status?: DestructionBatchStatus | null; limit?: number } = {},
  ): Observable<DestructionBatch[]> {
    return this.apiClient.get<DestructionBatch[]>('/pharmacy/destruction', {
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      status: options.status ?? undefined,
      limit: options.limit ?? 100,
    });
  }

  /** `GET /pharmacy/destruction/waste-report` — what left, and why, over a period. */
  wasteReport(
    options: { fromDate?: string | null; toDate?: string | null; pharmacyLocationId?: string | null } = {},
  ): Observable<WasteReport> {
    return this.apiClient.get<WasteReport>('/pharmacy/destruction/waste-report', {
      fromDate: options.fromDate ?? undefined,
      toDate: options.toDate ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
    });
  }

  /** `POST /pharmacy/destruction` — raises a Draft batch. Nothing has left the shelf yet. */
  open(
    request: { pharmacyLocationId: string; method: DisposalMethod; notes: string | null },
    idempotencyKey: string,
  ): Observable<string> {
    return this.apiClient.post<string>('/pharmacy/destruction', request, idempotencyKey);
  }

  /** `POST /pharmacy/destruction/{id}/lines` — one product, one quantity, one reason. */
  addLine(
    batchId: string,
    request: {
      medicationProductId: string;
      quantity: number;
      reason: DisposalReason;
      stockLotId: string | null;
      reasonItemId: string | null;
    },
  ): Observable<string> {
    return this.apiClient.post<string>(`/pharmacy/destruction/${batchId}/lines`, request);
  }

  /**
   * `POST /pharmacy/destruction/{id}/authorise` — a witness is required where policy says so, and never
   * the authoriser. The server decides that; this only carries who was named.
   */
  authorise(batchId: string, witnessUserId: string | null): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/destruction/${batchId}/authorise`, { witnessUserId });
  }

  /** `POST /pharmacy/destruction/{id}/destroy` — the stock leaves the ledger here and does not come back. */
  destroy(batchId: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/destruction/${batchId}/destroy`, {}, idempotencyKey);
  }

  /**
   * `POST /pharmacy/destruction/{id}/certificate` — files the document against the batch.
   *
   * Takes an attachment that already exists: the server checks its classification is
   * `WasteDestructionCertificate` and refuses anything else, because the classification is what decides
   * who may see the document. See the page for why the file cannot be uploaded from here yet.
   */
  attachCertificate(batchId: string, attachmentId: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/destruction/${batchId}/certificate`, { attachmentId });
  }
}
