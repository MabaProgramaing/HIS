import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Branch, CreateBranchRequest } from './branch.models';

@Injectable({ providedIn: 'root' })
export class BranchService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<Branch[]> {
    return this.apiClient.get<Branch[]>('/billing/branches', { includeInactive });
  }

  create(request: CreateBranchRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/branches', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/branches/${id}/active`, { isActive });
  }
}
