import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PatientMedicationProfile, ProfileEventKind } from './patient-profile.models';

@Injectable({ providedIn: 'root' })
export class PatientProfileService {
  private readonly apiClient = inject(ApiClient);

  /** One read for the whole page (HIS-065); the timeline is filtered and paged server-side. */
  profile(
    patientId: string,
    options: { kinds?: ProfileEventKind[]; fromDate?: string | null; toDate?: string | null; pageNumber?: number; pageSize?: number } = {},
  ): Observable<PatientMedicationProfile> {
    return this.apiClient.get<PatientMedicationProfile>(`/pharmacy/patients/${patientId}/profile`, {
      kinds: options.kinds?.length ? options.kinds : undefined,
      fromDate: options.fromDate ?? undefined,
      toDate: options.toDate ?? undefined,
      pageNumber: options.pageNumber ?? 1,
      pageSize: options.pageSize ?? 50,
    });
  }
}
