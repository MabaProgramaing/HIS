import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class PhysioAssessmentService {
  private readonly apiClient = inject(ApiClient);

  /** Records the assessment against the visit it was taken in (one per visit). */
  record(encounterId: string, content: unknown): Observable<string> {
    return this.apiClient.post<string>('/emr/physiotherapy-assessments', { encounterId, content }, crypto.randomUUID());
  }
}
