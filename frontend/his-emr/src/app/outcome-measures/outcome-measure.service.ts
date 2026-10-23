import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '@greenland/his-shared';
import { OutcomeInstrumentEntry, OutcomeMeasure, RecordOutcomeMeasureRequest } from './outcome-measure.models';

@Injectable({ providedIn: 'root' })
export class OutcomeMeasureService {
  private readonly apiClient = inject(ApiClient);

  instruments(): Observable<OutcomeInstrumentEntry[]> {
    return this.apiClient.get<OutcomeInstrumentEntry[]>('/emr/outcome-measures/instruments');
  }

  setActive(code: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/emr/outcome-measures/instruments/${code}/active`, { isActive });
  }

  forPatient(patientId: string): Observable<OutcomeMeasure[]> {
    return this.apiClient.get<OutcomeMeasure[]>(`/emr/outcome-measures/patient/${patientId}`);
  }

  record(request: RecordOutcomeMeasureRequest): Observable<string> {
    return this.apiClient.post<string>('/emr/outcome-measures', request, crypto.randomUUID());
  }

  markEnteredInError(id: string, reasonItemId: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/outcome-measures/${id}/entered-in-error`, { reasonItemId });
  }
}
