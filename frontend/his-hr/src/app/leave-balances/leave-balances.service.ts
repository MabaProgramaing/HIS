import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { LeaveBalance, LeaveLedgerEntry } from './leave-balances.models';

@Injectable({ providedIn: 'root' })
export class LeaveBalanceService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, leaveTypeId: string | null, policyYear: number | null): Observable<LeaveBalance[]> {
    return this.apiClient.get<LeaveBalance[]>('/hr/leave-balances', {
      employeeId: employeeId ?? undefined,
      leaveTypeId: leaveTypeId ?? undefined,
      policyYear: policyYear ?? undefined,
    });
  }

  listLedger(employeeId: string, leaveTypeId: string, policyYear: number): Observable<LeaveLedgerEntry[]> {
    return this.apiClient.get<LeaveLedgerEntry[]>('/hr/leave-balances/ledger', { employeeId, leaveTypeId, policyYear });
  }

  adjust(employeeId: string, leaveTypeId: string, policyYear: number, signedAmount: number, notes: string): Observable<void> {
    return this.apiClient.post<void>('/hr/leave-balances/adjust', { employeeId, leaveTypeId, policyYear, signedAmount, notes }, crypto.randomUUID());
  }

  accrue(employeeId: string, asOfDate: string): Observable<number> {
    return this.apiClient.post<number>('/hr/leave-balances/accrue', { employeeId, asOfDate }, crypto.randomUUID());
  }
}
