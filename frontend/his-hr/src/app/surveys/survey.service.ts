import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateSurveyRequest, Survey, SurveyDetail, SurveyResults } from './survey.models';

@Injectable({ providedIn: 'root' })
export class SurveyService {
  private readonly apiClient = inject(ApiClient);

  list(surveyType: number | null, status: string | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<Survey>> {
    return this.apiClient.get<OffsetPagedResponse<Survey>>('/hr/surveys', {
      surveyType: surveyType ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<SurveyDetail> {
    return this.apiClient.get<SurveyDetail>(`/hr/surveys/${id}`);
  }

  getResults(id: string): Observable<SurveyResults> {
    return this.apiClient.get<SurveyResults>(`/hr/surveys/${id}/results`);
  }

  create(request: CreateSurveyRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/surveys', request, idempotencyKey);
  }

  publish(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/surveys/${id}/publish`, {});
  }

  close(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/surveys/${id}/close`, {});
  }
}
