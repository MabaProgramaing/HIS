import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AfterHoursAction,
  AfterHoursEvent,
  RoutingOutcome,
  RoutingRule,
  SaveRoutingRuleRequest,
  TestRoutingRequest,
} from './routing.models';

/**
 * Service routing and after-hours working (spec §4, §14; HIS-091): the rules that decide which
 * pharmacy an order belongs to, a way to try one before it goes live, and the record of what
 * happened while a location was closed.
 */
@Injectable({ providedIn: 'root' })
export class PharmacyRoutingService {
  private readonly apiClient = inject(ApiClient);

  rules(facilityId: string | null = null, activeOnly = true): Observable<RoutingRule[]> {
    return this.apiClient.get<RoutingRule[]>('/pharmacy/routing/rules', {
      facilityId: facilityId ?? undefined,
      activeOnly,
    });
  }

  saveRule(request: SaveRoutingRuleRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/routing/rules', request);
  }

  deactivateRule(id: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/routing/rules/${id}/deactivate`, {});
  }

  /** Tries the rules against a hypothetical order and changes nothing. */
  test(request: TestRoutingRequest): Observable<RoutingOutcome> {
    return this.apiClient.post<RoutingOutcome>('/pharmacy/routing/test', request);
  }

  reroute(pharmacyOrderId: string): Observable<RoutingOutcome> {
    return this.apiClient.post<RoutingOutcome>(`/pharmacy/routing/orders/${pharmacyOrderId}/reroute`, {});
  }

  afterHours(
    days = 30,
    pharmacyLocationId: string | null = null,
    action: AfterHoursAction | null = null,
  ): Observable<AfterHoursEvent[]> {
    return this.apiClient.get<AfterHoursEvent[]>('/pharmacy/routing/after-hours', {
      days,
      pharmacyLocationId: pharmacyLocationId ?? undefined,
      action: action ?? undefined,
    });
  }
}
