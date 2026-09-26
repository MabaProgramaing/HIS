import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

/**
 * A receipt's medication lots as the pharmacy module reports them (HIS-077). Read only from here:
 * accepting or rejecting a lot is a pharmacist's decision, taken in the pharmacy app under a
 * pharmacy permission. Inventory shows it so a storekeeper looking at the receipt can see that some
 * of what arrived is not dispensable yet, and why.
 */
export interface ReceiptPharmaceuticalAcceptance {
  id: string;
  goodsReceiptLineId: string;
  itemCode: string;
  itemName: string;
  lotNumber: string | null;
  receivedQuantity: number;
  medicationGenericName: string;
  outcome: 'Pending' | 'Accepted' | 'Rejected';
  rejectionReasonName: string | null;
  decidedByName: string | null;
  decidedAt: string | null;
}

@Injectable({ providedIn: 'root' })
export class PharmaceuticalAcceptanceService {
  private readonly apiClient = inject(ApiClient);

  forReceipt(goodsReceiptId: string): Observable<ReceiptPharmaceuticalAcceptance[]> {
    return this.apiClient.get<ReceiptPharmaceuticalAcceptance[]>('/pharmacy/acceptance', {
      goodsReceiptId,
      pendingOnly: false,
    });
  }
}
