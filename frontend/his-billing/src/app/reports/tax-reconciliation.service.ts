import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { TaxReconciliation } from './tax-reconciliation.models';

@Injectable({ providedIn: 'root' })
export class TaxReconciliationService {
  private readonly apiClient = inject(ApiClient);

  get(): Observable<TaxReconciliation> {
    return this.apiClient.get<TaxReconciliation>('/billing/tax-transactions/reconciliation');
  }
}
