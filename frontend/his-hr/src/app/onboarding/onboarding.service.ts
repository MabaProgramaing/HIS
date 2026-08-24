import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateOnboardingTemplateRequest,
  OnboardingInstanceDetail,
  OnboardingInstanceSummary,
  OnboardingTemplateDetail,
  OnboardingTemplateSummary,
} from './onboarding.models';

@Injectable({ providedIn: 'root' })
export class OnboardingService {
  private readonly apiClient = inject(ApiClient);

  listTemplates(includeInactive: boolean, pageNumber: number, pageSize = 20): Observable<OffsetPagedResponse<OnboardingTemplateSummary>> {
    return this.apiClient.get<OffsetPagedResponse<OnboardingTemplateSummary>>('/hr/onboarding-templates', {
      includeInactive,
      pageNumber,
      pageSize,
    });
  }

  getTemplateById(id: string): Observable<OnboardingTemplateDetail> {
    return this.apiClient.get<OnboardingTemplateDetail>(`/hr/onboarding-templates/${id}`);
  }

  createTemplate(request: CreateOnboardingTemplateRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/onboarding-templates', request, idempotencyKey);
  }

  updateTemplate(id: string, request: CreateOnboardingTemplateRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/onboarding-templates/${id}`, { id, ...request });
  }

  setTemplateActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/onboarding-templates/${id}/active`, { isActive });
  }

  listInstances(
    employeeId: string | null,
    status: string | null,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<OnboardingInstanceSummary>> {
    return this.apiClient.get<OffsetPagedResponse<OnboardingInstanceSummary>>('/hr/onboarding', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getInstanceById(id: string): Observable<OnboardingInstanceDetail> {
    return this.apiClient.get<OnboardingInstanceDetail>(`/hr/onboarding/${id}`);
  }

  start(employeeId: string, templateId: string | null, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/onboarding/start', { employeeId, templateId }, idempotencyKey);
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/onboarding/${id}/cancel`, {});
  }

  completeTask(taskId: string, evidenceNote: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/onboarding/tasks/${taskId}/complete`, { evidenceNote });
  }

  skipTask(taskId: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/onboarding/tasks/${taskId}/skip`, { reason });
  }
}
