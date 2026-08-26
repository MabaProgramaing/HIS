import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ApReconciliation } from './ap-reconciliation.models';

@Injectable({ providedIn: 'root' })
export class ApReconciliationService {
  private readonly apiClient = inject(ApiClient);

  get(): Observable<ApReconciliation> {
    return this.apiClient.get<ApReconciliation>('/billing/reports/ap-reconciliation');
  }
}
