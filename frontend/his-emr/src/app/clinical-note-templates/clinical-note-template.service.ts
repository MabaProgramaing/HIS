import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ClinicalNoteType } from '../clinical-notes/clinical-note.models';
import { ClinicalNoteTemplate, ClinicalNoteTemplateVersion, CreateClinicalNoteTemplateRequest } from './clinical-note-template.models';

@Injectable({ providedIn: 'root' })
export class ClinicalNoteTemplateService {
  private readonly apiClient = inject(ApiClient);

  list(noteType?: ClinicalNoteType): Observable<ClinicalNoteTemplate[]> {
    return this.apiClient.get<ClinicalNoteTemplate[]>('/emr/clinical-note-templates', { noteType });
  }

  getActiveVersion(templateId: string): Observable<ClinicalNoteTemplateVersion> {
    return this.apiClient.get<ClinicalNoteTemplateVersion>(`/emr/clinical-note-templates/${templateId}/active-version`);
  }

  create(request: CreateClinicalNoteTemplateRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/clinical-note-templates', request, crypto.randomUUID());
  }

  publishVersion(templateId: string, fieldDefinitionsJson: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/emr/clinical-note-templates/${templateId}/versions`, { fieldDefinitionsJson }, crypto.randomUUID());
  }
}
