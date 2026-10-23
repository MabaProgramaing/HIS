import { Injectable, inject } from '@angular/core';
import { ApiClient } from '../../http/api-client.service';
import { Observable } from 'rxjs';
import { FacilityLayout } from './hospital-map.models';

@Injectable({ providedIn: 'root' })
export class HospitalMapService {
  private readonly apiClient = inject(ApiClient);

  getLayout(building?: string): Observable<FacilityLayout> {
    return this.apiClient.get<FacilityLayout>('/facility/layout', { building });
  }

  /** The floor's plan image. Fetched with the session, never from a public URL. */
  getFloorPlan(floorId: string): Observable<Blob> {
    return this.apiClient.getBlob(`/facility/floors/${floorId}/plan`);
  }
}
