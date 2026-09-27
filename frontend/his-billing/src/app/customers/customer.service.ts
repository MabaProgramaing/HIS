import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateCustomerGroupRequest, CreateCustomerRequest, Customer, CustomerGroup } from './customer.models';

@Injectable({ providedIn: 'root' })
export class CustomerService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<Customer[]> {
    return this.apiClient.get<Customer[]>('/billing/customers', { includeInactive });
  }

  create(request: CreateCustomerRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/customers', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/customers/${id}/active`, { isActive });
  }

  assignGroup(id: string, customerGroupId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/customers/${id}/group`, { customerGroupId });
  }

  setCurrency(id: string, currencyCode: string | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/customers/${id}/currency`, { currencyCode });
  }

  listGroups(includeInactive = false): Observable<CustomerGroup[]> {
    return this.apiClient.get<CustomerGroup[]>('/billing/customer-groups', { includeInactive });
  }

  createGroup(request: CreateCustomerGroupRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/customer-groups', request, idempotencyKey);
  }

  setGroupActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/customer-groups/${id}/active`, { isActive });
  }
}
