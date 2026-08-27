import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateFacilityBankAccountRequest,
  FacilityBankAccount,
  UpdateFacilityBankAccountRequest,
} from './facility-bank-account.models';

@Injectable({ providedIn: 'root' })
export class FacilityBankAccountService {
  private readonly apiClient = inject(ApiClient);

  list(
    facilityId: string | null,
    includeInactive: boolean,
    pageNumber = 1,
    pageSize = 100,
  ): Observable<OffsetPagedResponse<FacilityBankAccount>> {
    return this.apiClient.get<OffsetPagedResponse<FacilityBankAccount>>('/hr/facility-bank-accounts', {
      facilityId: facilityId ?? undefined,
      includeInactive,
      pageNumber,
      pageSize,
    });
  }

  create(request: CreateFacilityBankAccountRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/facility-bank-accounts', request, idempotencyKey);
  }

  update(request: UpdateFacilityBankAccountRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/facility-bank-accounts/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/facility-bank-accounts/${id}/active`, { isActive });
  }
}
