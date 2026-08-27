import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ArReconciliation } from './ar-reconciliation.models';

@Injectable({ providedIn: 'root' })
export class ArReconciliationService {
  private readonly apiClient = inject(ApiClient);

  get(): Observable<ArReconciliation> {
    return this.apiClient.get<ArReconciliation>('/billing/reports/ar-reconciliation');
  }
}
