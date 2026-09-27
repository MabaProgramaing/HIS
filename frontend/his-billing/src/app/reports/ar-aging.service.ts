import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ArAgingReport } from './ar-aging.models';

@Injectable({ providedIn: 'root' })
export class ArAgingService {
  private readonly apiClient = inject(ApiClient);

  get(asOfDate: string | null = null, companyId: string | null = null): Observable<ArAgingReport> {
    return this.apiClient.get<ArAgingReport>('/billing/reports/ar-aging', { asOfDate: asOfDate ?? undefined, companyId: companyId ?? undefined });
  }
}
