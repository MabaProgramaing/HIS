import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateCustomerRequest, Customer } from './customer.models';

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
}
