import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ApiClient, ApiConfigService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PolicyAssistantAnswer, PolicyDocument } from './policy-document.models';

@Injectable({ providedIn: 'root' })
export class PolicyDocumentService {
  private readonly apiClient = inject(ApiClient);
  private readonly http = inject(HttpClient);
  private readonly apiConfig = inject(ApiConfigService);

  list(includeInactive: boolean): Observable<PolicyDocument[]> {
    return this.apiClient.get<PolicyDocument[]>('/hr/policy-documents', { includeInactive });
  }

  upload(title: string, category: string | null, file: File): Observable<{ id: string }> {
    const formData = new FormData();
    formData.set('title', title);
    if (category) formData.set('category', category);
    formData.set('file', file, file.name);

    return this.apiClient.post<{ id: string }>('/hr/policy-documents', formData);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/policy-documents/${id}/active`, { isActive });
  }

  ask(question: string): Observable<PolicyAssistantAnswer> {
    return this.apiClient.post<PolicyAssistantAnswer>('/hr/policy-documents/ask', { question });
  }

  download(id: string, fileName: string): void {
    this.http.get(`${this.apiConfig.apiBaseUrl}/hr/policy-documents/${id}/download`, { responseType: 'blob', withCredentials: true }).subscribe((blob) => {
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = fileName;
      anchor.click();
      URL.revokeObjectURL(url);
    });
  }
}
