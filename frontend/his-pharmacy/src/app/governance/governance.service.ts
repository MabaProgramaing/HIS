import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { BreakGlassAccess, BreakGlassReviewOutcome, PharmacyDiagnostics } from './governance.models';

/** Break-glass access and integration diagnostics (spec §47, §51; HIS-099). */
@Injectable({ providedIn: 'root' })
export class PharmacyGovernanceService {
  private readonly apiClient = inject(ApiClient);

  breakGlass(unreviewedOnly = true): Observable<BreakGlassAccess[]> {
    return this.apiClient.get<BreakGlassAccess[]>('/pharmacy/break-glass', { unreviewedOnly });
  }

  openBreakGlass(patientId: string, reason: string, reasonItemId: string | null = null): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/break-glass', { patientId, reason, reasonItemId });
  }

  review(id: string, outcome: BreakGlassReviewOutcome, note: string | null = null): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/break-glass/${id}/review`, { outcome, note });
  }

  diagnostics(): Observable<PharmacyDiagnostics> {
    return this.apiClient.get<PharmacyDiagnostics>('/pharmacy/diagnostics');
  }
}
