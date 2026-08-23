import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateGoodsReceiptRequest } from './goods-receipt.models';

@Injectable({ providedIn: 'root' })
export class GoodsReceiptService {
  private readonly apiClient = inject(ApiClient);

  create(request: CreateGoodsReceiptRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/api/v1/inventory/goods-receipts', request, idempotencyKey);
  }
}
