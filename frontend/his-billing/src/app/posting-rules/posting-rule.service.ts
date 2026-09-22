import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePostingRuleRequest, PostingRule, PostingRuleEventType, UpdatePostingRuleRequest } from './posting-rule.models';

@Injectable({ providedIn: 'root' })
export class PostingRuleService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<PostingRule[]> {
    return this.apiClient.get<PostingRule[]>('/billing/posting-rules');
  }

  eventTypes(): Observable<PostingRuleEventType[]> {
    return this.apiClient.get<PostingRuleEventType[]>('/billing/posting-rules/event-types');
  }

  create(request: CreatePostingRuleRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/posting-rules', request, idempotencyKey);
  }

  update(id: string, request: UpdatePostingRuleRequest): Observable<void> {
    return this.apiClient.put<void>(`/billing/posting-rules/${id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/posting-rules/${id}/active`, { isActive });
  }
}
