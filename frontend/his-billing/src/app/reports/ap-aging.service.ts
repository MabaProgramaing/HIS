import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ApAgingReport } from './ap-aging.models';

@Injectable({ providedIn: 'root' })
export class ApAgingService {
  private readonly apiClient = inject(ApiClient);

  get(asOfDate: string | null = null, companyId: string | null = null): Observable<ApAgingReport> {
    return this.apiClient.get<ApAgingReport>('/billing/reports/ap-aging', { asOfDate: asOfDate ?? undefined, companyId: companyId ?? undefined });
  }
}
