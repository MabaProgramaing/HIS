import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ReconciliationCenter } from './reconciliation-center.models';

@Injectable({ providedIn: 'root' })
export class ReconciliationCenterService {
  private readonly apiClient = inject(ApiClient);

  get(): Observable<ReconciliationCenter> {
    return this.apiClient.get<ReconciliationCenter>('/billing/reports/reconciliation-center');
  }
}
