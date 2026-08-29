import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddBarcodeRequest,
  CreateLabelTemplateRequest,
  ItemBarcode,
  LabelPurpose,
  LabelTemplate,
  ScanResolution,
} from './barcode.models';

@Injectable({ providedIn: 'root' })
export class BarcodeService {
  private readonly apiClient = inject(ApiClient);

  /** One read: item, batch and expiry, with a warning if the batch is recalled or expired. */
  resolve(code: string): Observable<ScanResolution> {
    return this.apiClient.get<ScanResolution>('/inventory/barcodes/resolve', { code });
  }

  list(itemId: string | null, includeInactive = false): Observable<ItemBarcode[]> {
    return this.apiClient.get<ItemBarcode[]>('/inventory/barcodes', {
      itemId: itemId ?? undefined,
      includeInactive,
    });
  }

  add(request: AddBarcodeRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>('/inventory/barcodes', request, idempotencyKey);
  }

  deactivate(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/barcodes/${id}/deactivate`, {}, idempotencyKey);
  }

  listTemplates(purpose: LabelPurpose | null, includeInactive = false): Observable<LabelTemplate[]> {
    return this.apiClient.get<LabelTemplate[]>('/inventory/barcodes/label-templates', {
      purpose: purpose ?? undefined,
      includeInactive,
    });
  }

  createTemplate(request: CreateLabelTemplateRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>('/inventory/barcodes/label-templates', request, idempotencyKey);
  }

  setDefaultTemplate(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/barcodes/label-templates/${id}/default`, {}, idempotencyKey);
  }
}
