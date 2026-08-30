import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  Admission,
  AdmissionSource,
  AdmissionTransfer,
  AdmissionType,
  AvailableBed,
  BedInfo,
  InpatientCensusItem,
  Room,
  Ward,
} from './adt.models';

@Injectable({ providedIn: 'root' })
export class AdtService {
  private readonly apiClient = inject(ApiClient);

  getCensus(wardId: string | null): Observable<InpatientCensusItem[]> {
    return this.apiClient.get<InpatientCensusItem[]>('/emr/adt/census', { wardId: wardId ?? undefined });
  }

  listWards(includeInactive = false): Observable<Ward[]> {
    return this.apiClient.get<Ward[]>('/emr/adt/wards', { includeInactive });
  }

  createWard(code: string, nameEn: string, nameAr: string | null, careLevel = 'General'): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/adt/wards', { code, nameEn, nameAr, careLevel }, crypto.randomUUID());
  }

  listRooms(wardId: string): Observable<Room[]> {
    return this.apiClient.get<Room[]>(`/emr/adt/wards/${wardId}/rooms`);
  }

  createRoom(wardId: string, code: string, nameEn: string | null): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/adt/rooms', { wardId, code, nameEn }, crypto.randomUUID());
  }

  listBeds(roomId: string): Observable<BedInfo[]> {
    return this.apiClient.get<BedInfo[]>(`/emr/adt/rooms/${roomId}/beds`);
  }

  createBed(roomId: string, code: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/adt/beds', { roomId, code }, crypto.randomUUID());
  }

  setBedServiceState(bedId: string, inService: boolean): Observable<void> {
    return this.apiClient.put<void>(`/emr/adt/beds/${bedId}/service`, { inService });
  }

  listAvailableBeds(wardId?: string): Observable<AvailableBed[]> {
    return this.apiClient.get<AvailableBed[]>('/emr/adt/beds/available', { wardId });
  }

  admit(request: {
    patientId: string;
    admissionType: AdmissionType;
    source: AdmissionSource;
    bedId: string;
    encounterId?: string | null;
    admittingDiagnosisId?: string | null;
    admittingDiagnosisText?: string | null;
    plannedDischargeAt?: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/adt/admissions', request, crypto.randomUUID());
  }

  listAdmissionsForPatient(patientId: string): Observable<Admission[]> {
    return this.apiClient.get<Admission[]>(`/emr/adt/admissions/patient/${patientId}`);
  }

  listActiveAdmissions(wardId?: string): Observable<Admission[]> {
    return this.apiClient.get<Admission[]>('/emr/adt/admissions/active', { wardId });
  }

  transfer(admissionId: string, request: {
    toBedId?: string | null;
    toProviderId?: string | null;
    isIcuTransfer?: boolean;
    reasonItemId?: string | null;
    reason?: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/emr/adt/admissions/${admissionId}/transfers`, request, crypto.randomUUID());
  }

  listTransfers(admissionId: string): Observable<AdmissionTransfer[]> {
    return this.apiClient.get<AdmissionTransfer[]>(`/emr/adt/admissions/${admissionId}/transfers`);
  }

  planDischarge(admissionId: string, plannedDischargeAt: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/adt/admissions/${admissionId}/plan-discharge`, { plannedDischargeAt });
  }

  discharge(admissionId: string, disposition: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/adt/admissions/${admissionId}/discharge`, { disposition });
  }

  cancel(admissionId: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/adt/admissions/${admissionId}/cancel`, { reason });
  }
}
