import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { BusinessRuleDefinition, CreateBusinessRuleDefinitionRequest, UpdateBusinessRuleDefinitionRequest } from './business-rules.models';

@Injectable({ providedIn: 'root' })
export class BusinessRulesService {
  private readonly apiClient = inject(ApiClient);

  list(category: string | null, isActive: boolean | null): Observable<BusinessRuleDefinition[]> {
    return this.apiClient.get<BusinessRuleDefinition[]>('/hr/business-rules', {
      category: category ?? undefined,
      isActive: isActive ?? undefined,
    });
  }

  getById(id: string): Observable<BusinessRuleDefinition> {
    return this.apiClient.get<BusinessRuleDefinition>(`/hr/business-rules/${id}`);
  }

  create(request: CreateBusinessRuleDefinitionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/business-rules', request, idempotencyKey);
  }

  update(id: string, request: UpdateBusinessRuleDefinitionRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/business-rules/${id}`, { id, ...request });
  }

  activate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/business-rules/${id}/activate`, {});
  }

  deactivate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/business-rules/${id}/deactivate`, {});
  }
}
