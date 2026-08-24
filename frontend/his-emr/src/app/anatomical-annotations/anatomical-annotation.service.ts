import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AddAnatomicalAnnotationRequest, AnatomicalAnnotation, BodyMapView } from './anatomical-annotation.models';

@Injectable({ providedIn: 'root' })
export class AnatomicalAnnotationService {
  private readonly apiClient = inject(ApiClient);

  listForView(patientId: string, bodyMapView: BodyMapView): Observable<AnatomicalAnnotation[]> {
    return this.apiClient.get<AnatomicalAnnotation[]>(`/emr/anatomical-annotations/patient/${patientId}/view/${bodyMapView}`);
  }

  add(request: AddAnatomicalAnnotationRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/anatomical-annotations', request, crypto.randomUUID());
  }

  remove(id: string): Observable<void> {
    return this.apiClient.delete<void>(`/emr/anatomical-annotations/${id}`);
  }
}
