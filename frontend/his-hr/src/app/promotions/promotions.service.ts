import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PromoteEmployeeRequest, PromoteEmployeeResult, PromotionHistory } from './promotions.models';

@Injectable({ providedIn: 'root' })
export class PromotionService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<PromotionHistory>> {
    return this.apiClient.get<OffsetPagedResponse<PromotionHistory>>('/hr/promotions', {
      employeeId: employeeId ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  promote(request: PromoteEmployeeRequest, idempotencyKey: string): Observable<PromoteEmployeeResult> {
    return this.apiClient.post<PromoteEmployeeResult>('/hr/promotions', request, idempotencyKey);
  }
}
