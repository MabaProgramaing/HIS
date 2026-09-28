import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AccountActivity } from './account-activity.models';

@Injectable({ providedIn: 'root' })
export class AccountActivityService {
  private readonly apiClient = inject(ApiClient);

  get(accountId: string, from: string, to: string, companyId: string | null = null, branchId: string | null = null): Observable<AccountActivity> {
    return this.apiClient.get<AccountActivity>('/billing/reports/account-activity', {
      accountId,
      from,
      to,
      companyId: companyId ?? undefined,
      branchId: branchId ?? undefined,
    });
  }
}
