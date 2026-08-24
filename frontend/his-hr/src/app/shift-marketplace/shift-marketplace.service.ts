import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ShiftSwapRequest } from './shift-marketplace.models';

export interface CreateShiftSwapRequestRequest {
  type: number;
  requesterEmployeeId: string;
  requesterEntryId: string;
  targetEmployeeId: string;
  targetEntryId: string | null;
  reason: string | null;
}

@Injectable({ providedIn: 'root' })
export class ShiftMarketplaceService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: string | null): Observable<ShiftSwapRequest[]> {
    return this.apiClient.get<ShiftSwapRequest[]>('/hr/shift-marketplace', { employeeId: employeeId ?? undefined, status: status ?? undefined });
  }

  getById(id: string): Observable<ShiftSwapRequest> {
    return this.apiClient.get<ShiftSwapRequest>(`/hr/shift-marketplace/${id}`);
  }

  create(request: CreateShiftSwapRequestRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/shift-marketplace', request, idempotencyKey);
  }

  approve(id: string, decidedByEmployeeId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/shift-marketplace/${id}/approve`, { decidedByEmployeeId, comments });
  }

  reject(id: string, decidedByEmployeeId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/shift-marketplace/${id}/reject`, { decidedByEmployeeId, comments });
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/shift-marketplace/${id}/cancel`, {});
  }
}
