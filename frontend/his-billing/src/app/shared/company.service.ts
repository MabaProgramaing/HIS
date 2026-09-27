import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

/** A legal entity of the group (spec §47); documents and journal lines are tagged with the one they belong to. */
export interface Company {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}

@Injectable({ providedIn: 'root' })
export class CompanyService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<Company[]> {
    return this.apiClient.get<Company[]>('/billing/companies', { includeInactive });
  }

  /** Moves a bank account, petty cash fund or fixed asset to a company (or none); later postings carry it. */
  assign(resource: 'bank-accounts' | 'petty-cash-funds' | 'fixed-assets', id: string, companyId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/${resource}/${id}/company`, { companyId });
  }
}
