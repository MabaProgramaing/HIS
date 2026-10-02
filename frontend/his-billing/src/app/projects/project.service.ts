import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateProjectRequest, Project } from './project.models';

@Injectable({ providedIn: 'root' })
export class ProjectService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<Project[]> {
    return this.apiClient.get<Project[]>('/billing/projects', { includeInactive });
  }

  create(request: CreateProjectRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/projects', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/projects/${id}/active`, { isActive });
  }
}
