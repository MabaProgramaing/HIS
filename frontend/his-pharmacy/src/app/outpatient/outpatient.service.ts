import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateOutpatientPrescriptionRequest,
  EnterExternalPrescriptionRequest,
  OutpatientDispensingPolicy,
  OutpatientPrescription,
  RefillEligibility,
} from './outpatient.models';

/**
 * Outpatient prescriptions (spec §13; HIS-083): supply, repeats, validity and the refill rules. The
 * fill itself is a dispense, so it goes through the dispensing endpoints -- this is the prescription
 * around it and the question of whether the next one may go out today.
 */
@Injectable({ providedIn: 'root' })
export class OutpatientPrescriptionService {
  private readonly apiClient = inject(ApiClient);

  prescriptions(
    options: { patientId?: string | null; pharmacyOrderId?: string | null; openOnly?: boolean; facilityId?: string | null } = {},
  ): Observable<OutpatientPrescription[]> {
    return this.apiClient.get<OutpatientPrescription[]>('/pharmacy/outpatient/prescriptions', {
      patientId: options.patientId ?? undefined,
      pharmacyOrderId: options.pharmacyOrderId ?? undefined,
      openOnly: options.openOnly ?? undefined,
      facilityId: options.facilityId ?? undefined,
    });
  }

  /** Whether this prescription may be filled now; the answer names the refusal and says if it can be overridden. */
  refillCheck(id: string): Observable<RefillEligibility> {
    return this.apiClient.get<RefillEligibility>(`/pharmacy/outpatient/prescriptions/${id}/refill-check`);
  }

  create(request: CreateOutpatientPrescriptionRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/outpatient/prescriptions', request);
  }

  enterExternal(request: EnterExternalPrescriptionRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/outpatient/prescriptions/external', request);
  }

  policy(facilityId: string | null = null): Observable<OutpatientDispensingPolicy> {
    return this.apiClient.get<OutpatientDispensingPolicy>('/pharmacy/outpatient/policy', {
      facilityId: facilityId ?? undefined,
    });
  }

  savePolicy(policy: Omit<OutpatientDispensingPolicy, 'id' | 'source'>): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/outpatient/policy', policy);
  }
}
