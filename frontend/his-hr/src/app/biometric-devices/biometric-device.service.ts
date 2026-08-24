import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { BiometricDevice, CreateBiometricDeviceRequest, UpdateBiometricDeviceRequest } from './biometric-device.models';

@Injectable({ providedIn: 'root' })
export class BiometricDeviceService {
  private readonly apiClient = inject(ApiClient);

  list(facilityId: string | null, includeInactive: boolean): Observable<BiometricDevice[]> {
    return this.apiClient.get<BiometricDevice[]>('/hr/biometric-devices', {
      facilityId: facilityId ?? undefined,
      includeInactive,
    });
  }

  getById(id: string): Observable<BiometricDevice> {
    return this.apiClient.get<BiometricDevice>(`/hr/biometric-devices/${id}`);
  }

  create(request: CreateBiometricDeviceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/biometric-devices', request, idempotencyKey);
  }

  update(request: UpdateBiometricDeviceRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/biometric-devices/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/biometric-devices/${id}/active`, { isActive });
  }
}
