import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { DirectReport, StaffDirectoryEntry } from './staff-directory.models';

@Injectable({ providedIn: 'root' })
export class StaffDirectoryService {
  private readonly apiClient = inject(ApiClient);

  search(
    search: string | null,
    orgUnitId: string | null,
    jobId: string | null,
    facilityId: string | null,
    pageNumber: number,
    pageSize = 50,
  ): Observable<OffsetPagedResponse<StaffDirectoryEntry>> {
    return this.apiClient.get<OffsetPagedResponse<StaffDirectoryEntry>>('/hr/staff-directory', {
      search: search ?? undefined,
      orgUnitId: orgUnitId ?? undefined,
      jobId: jobId ?? undefined,
      facilityId: facilityId ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getDirectReports(employeeId: string, asOfDate: string | null): Observable<DirectReport[]> {
    return this.apiClient.get<DirectReport[]>(`/hr/staff-directory/${employeeId}/direct-reports`, { asOfDate: asOfDate ?? undefined });
  }
}
