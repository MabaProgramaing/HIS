import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { WorkforceOperationsDashboard } from './workforce-operations.models';

@Injectable({ providedIn: 'root' })
export class WorkforceOperationsService {
  private readonly apiClient = inject(ApiClient);

  getDashboard(facilityId: string | null, orgUnitId: string | null): Observable<WorkforceOperationsDashboard> {
    return this.apiClient.get<WorkforceOperationsDashboard>('/hr/workforce-operations/dashboard', {
      facilityId: facilityId ?? undefined,
      orgUnitId: orgUnitId ?? undefined,
    });
  }
}
