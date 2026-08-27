import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { EmployeeAsset, IssueEmployeeAssetRequest, RecordAssetReturnRequest } from './employee-asset.models';

@Injectable({ providedIn: 'root' })
export class EmployeeAssetService {
  private readonly apiClient = inject(ApiClient);

  list(
    employeeId: string | null,
    assetType: number | null,
    status: string | null,
    pageNumber = 1,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<EmployeeAsset>> {
    return this.apiClient.get<OffsetPagedResponse<EmployeeAsset>>('/hr/employee-assets', {
      employeeId: employeeId ?? undefined,
      assetType: assetType ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<EmployeeAsset> {
    return this.apiClient.get<EmployeeAsset>(`/hr/employee-assets/${id}`);
  }

  issue(request: IssueEmployeeAssetRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/employee-assets', request, idempotencyKey);
  }

  recordReturn(id: string, request: RecordAssetReturnRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/employee-assets/${id}/return`, request);
  }
}
