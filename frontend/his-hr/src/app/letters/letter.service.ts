import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateLetterTemplateRequest, GeneratedLetter, LetterTemplate } from './letter.models';

@Injectable({ providedIn: 'root' })
export class LetterService {
  private readonly apiClient = inject(ApiClient);

  listTemplates(includeInactive: boolean, pageNumber = 1, pageSize = 200): Observable<OffsetPagedResponse<LetterTemplate>> {
    return this.apiClient.get<OffsetPagedResponse<LetterTemplate>>('/hr/letter-templates', { includeInactive, pageNumber, pageSize });
  }

  createTemplate(request: CreateLetterTemplateRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/letter-templates', request, idempotencyKey);
  }

  updateTemplate(id: string, name: string, letterType: number, bodyTemplate: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/letter-templates/${id}`, { id, name, letterType, bodyTemplate });
  }

  setTemplateActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/letter-templates/${id}/active`, { isActive });
  }

  listGenerated(employeeId: string | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<GeneratedLetter>> {
    return this.apiClient.get<OffsetPagedResponse<GeneratedLetter>>('/hr/generated-letters', {
      employeeId: employeeId ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  generate(employeeId: string, templateId: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/generated-letters/generate', { employeeId, templateId }, idempotencyKey);
  }
}
