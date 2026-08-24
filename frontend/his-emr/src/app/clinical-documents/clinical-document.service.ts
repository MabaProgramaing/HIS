import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ClinicalDocument, ClinicalDocumentType, DocumentConfidentialityLevel } from './clinical-document.models';

export interface UploadClinicalDocumentRequest {
  patientId: string;
  file: File;
  documentType: ClinicalDocumentType;
  encounterId: string | null;
  documentDate: string | null;
  sourceFacility: string | null;
  sourceProvider: string | null;
  department: string | null;
  description: string | null;
  confidentialityLevel: DocumentConfidentialityLevel;
  diagnosisId: string | null;
}

@Injectable({ providedIn: 'root' })
export class ClinicalDocumentService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(
    patientId: string,
    afterId: string | null,
    pageSize = 20,
    documentType?: ClinicalDocumentType,
  ): Observable<PaginatedResponse<ClinicalDocument>> {
    return this.apiClient.get<PaginatedResponse<ClinicalDocument>>(`/emr/documents/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
      documentType,
    });
  }

  upload(request: UploadClinicalDocumentRequest): Observable<{ id: string }> {
    const formData = new FormData();
    formData.set('patientId', request.patientId);
    formData.set('file', request.file);
    formData.set('documentType', request.documentType);
    formData.set('confidentialityLevel', request.confidentialityLevel);

    if (request.encounterId) formData.set('encounterId', request.encounterId);
    if (request.documentDate) formData.set('documentDate', request.documentDate);
    if (request.sourceFacility) formData.set('sourceFacility', request.sourceFacility);
    if (request.sourceProvider) formData.set('sourceProvider', request.sourceProvider);
    if (request.department) formData.set('department', request.department);
    if (request.description) formData.set('description', request.description);
    if (request.diagnosisId) formData.set('diagnosisId', request.diagnosisId);

    return this.apiClient.postFormData<{ id: string }>('/emr/documents', formData);
  }

  download(id: string): Observable<Blob> {
    return this.apiClient.getBlob(`/emr/documents/${id}/content`);
  }

  verify(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/documents/${id}/verify`, {});
  }
}
