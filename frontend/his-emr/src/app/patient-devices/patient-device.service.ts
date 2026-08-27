import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export interface PatientDevice {
  id: string;
  patientId: string;
  deviceTypeItemId: string | null;
  deviceTypeName: string;
  manufacturer: string | null;
  model: string | null;
  serialNumber: string | null;
  lotNumber: string | null;
  implantedOn: string;
  implantLocation: string | null;
  anatomicalStructureId: string | null;
  surgeonId: string | null;
  removedOn: string | null;
  removalReason: string | null;
  notes: string | null;
}

@Injectable({ providedIn: 'root' })
export class PatientDeviceService {
  private readonly apiClient = inject(ApiClient);

  record(request: {
    patientId: string;
    deviceTypeName: string | null;
    implantedOn: string;
    deviceTypeItemId?: string | null;
    manufacturer?: string | null;
    model?: string | null;
    serialNumber?: string | null;
    lotNumber?: string | null;
    implantLocation?: string | null;
    notes?: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/devices', request, crypto.randomUUID());
  }

  recordRemoval(id: string, removedOn: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/devices/${id}/removal`, { removedOn, reason });
  }

  listForPatient(patientId: string): Observable<PatientDevice[]> {
    return this.apiClient.get<PatientDevice[]>(`/emr/devices/patient/${patientId}`);
  }
}
