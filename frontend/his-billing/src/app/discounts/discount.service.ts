import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddDiscountRuleRequest,
  CodeLookup,
  CreateDiscountRuleSetRequest,
  DiscountCalculationPolicy,
  DiscountDirection,
  DiscountRuleSet,
  DiscountRuleSetQuery,
  SetDiscountCalculationPolicyRequest,
} from './discount.models';

@Injectable({ providedIn: 'root' })
export class DiscountService {
  private readonly apiClient = inject(ApiClient);

  listRuleSets(query: DiscountRuleSetQuery = {}): Observable<DiscountRuleSet[]> {
    return this.apiClient.get<DiscountRuleSet[]>('/billing/discount-rule-sets', { ...query });
  }

  createRuleSet(request: CreateDiscountRuleSetRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/discount-rule-sets', request, idempotencyKey);
  }

  addRule(ruleSetId: string, request: AddDiscountRuleRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/discount-rule-sets/${ruleSetId}/rules`, request, idempotencyKey);
  }

  setRuleSetActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/discount-rule-sets/${id}/active`, { isActive });
  }

  listPolicies(): Observable<DiscountCalculationPolicy[]> {
    return this.apiClient.get<DiscountCalculationPolicy[]>('/billing/discount-calculation-policies');
  }

  setPolicy(direction: DiscountDirection, request: SetDiscountCalculationPolicyRequest): Observable<void> {
    return this.apiClient.put<void>(`/billing/discount-calculation-policies/${direction}`, request);
  }

  /** Contracts a discount (or an invoice) can be scoped to. */
  listContracts(): Observable<CodeLookup[]> {
    return this.apiClient.get<CodeLookup[]>('/billing/contracts', { includeInactive: false });
  }

  /** Inventory item categories an Item-stage rule can target. */
  listItemCategories(): Observable<CodeLookup[]> {
    return this.apiClient.get<CodeLookup[]>('/inventory/item-categories', { includeInactive: false });
  }
}
