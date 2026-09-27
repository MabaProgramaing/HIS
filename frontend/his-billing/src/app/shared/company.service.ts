import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

/** A legal entity of the group (spec §47); documents and journal lines are tagged with the one they belong to. */
export interface Company {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
  /** The extra currency this company's financial statements are also shown translated into (spec §44), or null. */
  reportingCurrencyCode: string | null;
}

export interface WarehouseCompany {
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  companyId: string | null;
}

@Injectable({ providedIn: 'root' })
export class CompanyService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<Company[]> {
    return this.apiClient.get<Company[]>('/billing/companies', { includeInactive });
  }

  /** Every active warehouse with the company whose books its stock is on. */
  warehouses(): Observable<WarehouseCompany[]> {
    return this.apiClient.get<WarehouseCompany[]>('/billing/companies/warehouses');
  }

  /** Puts a warehouse's stock on a company's books (or none); later inventory postings carry it. */
  assignWarehouse(warehouseId: string, companyId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/companies/warehouses/${warehouseId}`, { companyId });
  }

  /** Moves a bank account, petty cash fund or fixed asset to a company (or none); later postings carry it. */
  assign(resource: 'bank-accounts' | 'petty-cash-funds' | 'fixed-assets', id: string, companyId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/${resource}/${id}/company`, { companyId });
  }

  /** Sets, or with null clears, the currency this company's statements are also shown translated into (spec §44). */
  setReportingCurrency(id: string, currencyCode: string | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/companies/${id}/reporting-currency`, { currencyCode });
  }
}
