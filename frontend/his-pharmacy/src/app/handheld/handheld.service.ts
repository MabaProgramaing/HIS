import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PharmacyScanResolution } from './handheld.models';

/** The handheld's one read (HIS-067): whatever was scanned, resolved by the server from its shape. */
@Injectable({ providedIn: 'root' })
export class HandheldService {
  private readonly apiClient = inject(ApiClient);

  resolve(code: string): Observable<PharmacyScanResolution> {
    return this.apiClient.post<PharmacyScanResolution>('/pharmacy/scan', { code });
  }
}
