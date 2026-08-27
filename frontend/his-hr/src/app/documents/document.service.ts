import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ApiClient, ApiConfigService, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { EmployeeDocument } from './document.models';

export interface DocumentOcrExtraction {
  documentNumber: string | null;
  issueDate: string | null;
  expiryDate: string | null;
  issuer: string | null;
  country: string | null;
}

export interface UploadEmployeeDocumentForm {
  employeeId: string;
  documentType: number;
  documentNumber: string | null;
  issueDate: string | null;
  expiryDate: string | null;
  issuer: string | null;
  country: string | null;
  confidentialityLevel: number;
  relatedEntityType: string | null;
  relatedEntityId: string | null;
  supersedesDocumentId: string | null;
  file: File;
}

@Injectable({ providedIn: 'root' })
export class DocumentService {
  private readonly apiClient = inject(ApiClient);
  private readonly http = inject(HttpClient);
  private readonly apiConfig = inject(ApiConfigService);

  list(
    employeeId: string | null,
    documentType: string | null,
    currentVersionOnly: boolean,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<EmployeeDocument>> {
    return this.apiClient.get<OffsetPagedResponse<EmployeeDocument>>('/hr/employee-documents', {
      employeeId: employeeId ?? undefined,
      documentType: documentType ?? undefined,
      currentVersionOnly,
      pageNumber,
      pageSize,
    });
  }

  expiring(daysAhead: number, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<EmployeeDocument>> {
    return this.apiClient.get<OffsetPagedResponse<EmployeeDocument>>('/hr/employee-documents/expiring', {
      daysAhead,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<EmployeeDocument> {
    return this.apiClient.get<EmployeeDocument>(`/hr/employee-documents/${id}`);
  }

  upload(form: UploadEmployeeDocumentForm): Observable<{ id: string }> {
    const formData = new FormData();
    formData.set('employeeId', form.employeeId);
    formData.set('documentType', String(form.documentType));
    formData.set('confidentialityLevel', String(form.confidentialityLevel));
    if (form.documentNumber) formData.set('documentNumber', form.documentNumber);
    if (form.issueDate) formData.set('issueDate', form.issueDate);
    if (form.expiryDate) formData.set('expiryDate', form.expiryDate);
    if (form.issuer) formData.set('issuer', form.issuer);
    if (form.country) formData.set('country', form.country);
    if (form.relatedEntityType) formData.set('relatedEntityType', form.relatedEntityType);
    if (form.relatedEntityId) formData.set('relatedEntityId', form.relatedEntityId);
    if (form.supersedesDocumentId) formData.set('supersedesDocumentId', form.supersedesDocumentId);
    formData.set('file', form.file, form.file.name);

    return this.apiClient.post<{ id: string }>('/hr/employee-documents', formData);
  }

  generateOcrExtraction(file: File): Observable<DocumentOcrExtraction> {
    const formData = new FormData();
    formData.set('file', file, file.name);

    return this.apiClient.post<DocumentOcrExtraction>('/hr/employee-documents/ocr-extract', formData);
  }

  verify(id: string, status: number, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/employee-documents/${id}/verify`, { status, notes });
  }

  delete(id: string): Observable<void> {
    return this.apiClient.delete<void>(`/hr/employee-documents/${id}`);
  }

  download(id: string, fileName: string): void {
    this.http.get(`${this.apiConfig.apiBaseUrl}/hr/employee-documents/${id}/download`, { responseType: 'blob', withCredentials: true }).subscribe((blob) => {
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = fileName;
      anchor.click();
      URL.revokeObjectURL(url);
    });
  }
}
