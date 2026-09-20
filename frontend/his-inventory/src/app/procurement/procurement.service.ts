import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { QuoteComparison, SupplierHint } from './procurement.models';

/** The two reads the wizard adds on top of the RFQ, quotation and purchase-order services (HIS-068). */
@Injectable({ providedIn: 'root' })
export class ProcurementService {
  private readonly apiClient = inject(ApiClient);

  supplierHints(itemIds: string[]): Observable<SupplierHint[]> {
    return this.apiClient.get<SupplierHint[]>('/inventory/rfqs/supplier-hints', { itemIds });
  }

  quoteComparison(rfqId: string): Observable<QuoteComparison> {
    return this.apiClient.get<QuoteComparison>(`/inventory/rfqs/${rfqId}/quote-comparison`);
  }
}
