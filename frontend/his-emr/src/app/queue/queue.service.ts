import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ClinicQueue, QueueAction, QueueCalled, QueueDisplay, QueuePriority } from './queue.models';

@Injectable({ providedIn: 'root' })
export class QueueService {
  private readonly apiClient = inject(ApiClient);

  get(filter: { departmentItemId?: string | null; providerId?: string | null; includeFinished?: boolean } = {}): Observable<ClinicQueue> {
    return this.apiClient.get<ClinicQueue>('/emr/queue', {
      departmentItemId: filter.departmentItemId ?? undefined,
      providerId: filter.providerId ?? undefined,
      includeFinished: filter.includeFinished ?? undefined,
    });
  }

  display(departmentItemId?: string | null): Observable<QueueDisplay> {
    return this.apiClient.get<QueueDisplay>('/emr/queue/display', { departmentItemId: departmentItemId ?? undefined });
  }

  addWalkIn(request: { patientId: string; providerId: string; departmentItemId: string; priority: QueuePriority }): Observable<{ id: string; ticketNumber: number }> {
    return this.apiClient.post<{ id: string; ticketNumber: number }>('/emr/queue/walk-ins', request, crypto.randomUUID());
  }

  callNext(providerId: string, roomItemId: string | null, finishCurrent: boolean): Observable<QueueCalled> {
    return this.apiClient.post<QueueCalled>('/emr/queue/call-next', { providerId, roomItemId, finishCurrent }, crypto.randomUUID());
  }

  act(
    id: string,
    action: QueueAction,
    body: { roomItemId?: string | null; encounterId?: string | null; priority?: QueuePriority | null } = {},
  ): Observable<void> {
    return this.apiClient.put<void>(`/emr/queue/${id}/${action}`, body);
  }
}
