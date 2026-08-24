import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Contract, CreateContractRequest, ReviseContractRequest, UpdateContractRequest } from './contract.models';

@Injectable({ providedIn: 'root' })
export class ContractService {
  private readonly apiClient = inject(ApiClient);

  list(
    employeeId: string | null,
    status: string | null,
    contractType: string | null,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<Contract>> {
    return this.apiClient.get<OffsetPagedResponse<Contract>>('/hr/contracts', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      contractType: contractType ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  expiring(daysAhead: number, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<Contract>> {
    return this.apiClient.get<OffsetPagedResponse<Contract>>('/hr/contracts/expiring', { daysAhead, pageNumber, pageSize });
  }

  getById(id: string): Observable<Contract> {
    return this.apiClient.get<Contract>(`/hr/contracts/${id}`);
  }

  create(request: CreateContractRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/contracts', request, idempotencyKey);
  }

  update(request: UpdateContractRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/contracts/${request.id}`, request);
  }

  revise(request: ReviseContractRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/contracts/${request.contractId}/revise`, request, idempotencyKey);
  }

  activate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/contracts/${id}/activate`, {});
  }

  suspend(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/contracts/${id}/suspend`, {});
  }

  reactivate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/contracts/${id}/reactivate`, {});
  }

  extend(id: string, newEndDate: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/contracts/${id}/extend`, { newEndDate });
  }

  terminate(id: string, terminationDate: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/contracts/${id}/terminate`, { terminationDate, reason });
  }

  signAsEmployee(id: string, signedBy: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/contracts/${id}/sign/employee`, { signedBy });
  }

  signAsHr(id: string, signedBy: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/contracts/${id}/sign/hr`, { signedBy });
  }
}
