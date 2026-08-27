import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateHrTicketRequest, HrTicket, TicketComment } from './hr-tickets.models';

@Injectable({ providedIn: 'root' })
export class HrTicketsService {
  private readonly apiClient = inject(ApiClient);

  list(
    employeeId: string | null,
    assignedAgentEmployeeId: string | null,
    category: number | null,
    status: number | null,
    pageNumber = 1,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<HrTicket>> {
    return this.apiClient.get<OffsetPagedResponse<HrTicket>>('/hr/tickets', {
      employeeId: employeeId ?? undefined,
      assignedAgentEmployeeId: assignedAgentEmployeeId ?? undefined,
      category: category ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<HrTicket> {
    return this.apiClient.get<HrTicket>(`/hr/tickets/${id}`);
  }

  create(request: CreateHrTicketRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/tickets', request, idempotencyKey);
  }

  assign(id: string, agentEmployeeId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/tickets/${id}/assign`, { agentEmployeeId });
  }

  startProgress(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/tickets/${id}/start-progress`, {});
  }

  escalate(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/tickets/${id}/escalate`, { reason });
  }

  resolve(id: string, resolutionNotes: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/tickets/${id}/resolve`, { resolutionNotes });
  }

  close(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/tickets/${id}/close`, {});
  }

  listComments(id: string): Observable<TicketComment[]> {
    return this.apiClient.get<TicketComment[]>(`/hr/tickets/${id}/comments`);
  }

  addComment(id: string, body: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/tickets/${id}/comments`, { body });
  }
}
