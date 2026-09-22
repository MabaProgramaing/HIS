import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PeriodClosingChecklist, PeriodClosingTaskType } from './period-closing.models';

@Injectable({ providedIn: 'root' })
export class PeriodClosingService {
  private readonly apiClient = inject(ApiClient);

  get(fiscalPeriodId: string): Observable<PeriodClosingChecklist> {
    return this.apiClient.get<PeriodClosingChecklist>('/billing/period-closing-checklists', { fiscalPeriodId });
  }

  create(fiscalPeriodId: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/period-closing-checklists', { fiscalPeriodId }, idempotencyKey);
  }

  completeItem(checklistId: string, taskType: PeriodClosingTaskType, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/period-closing-checklists/${checklistId}/items/${taskType}/complete`, { notes });
  }

  reopenItem(checklistId: string, taskType: PeriodClosingTaskType): Observable<void> {
    return this.apiClient.put<void>(`/billing/period-closing-checklists/${checklistId}/items/${taskType}/reopen`, {});
  }
}
