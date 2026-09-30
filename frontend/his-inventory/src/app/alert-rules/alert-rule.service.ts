import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AlertRuleCatalog, CreateAlertRuleRequest, InventoryAlertRule } from './alert-rule.models';

@Injectable({ providedIn: 'root' })
export class AlertRuleService {
  private readonly apiClient = inject(ApiClient);

  list(eventType: string | null = null, includeInactive = true): Observable<InventoryAlertRule[]> {
    return this.apiClient.get<InventoryAlertRule[]>('/inventory/alert-rules', {
      eventType: eventType ?? undefined,
      includeInactive,
    });
  }

  catalog(): Observable<AlertRuleCatalog> {
    return this.apiClient.get<AlertRuleCatalog>('/inventory/alert-rules/catalog');
  }

  create(request: CreateAlertRuleRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/alert-rules', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.post<void>(`/inventory/alert-rules/${id}/active`, { isActive });
  }

  delete(id: string): Observable<void> {
    return this.apiClient.delete<void>(`/inventory/alert-rules/${id}`);
  }
}
