import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { LeaveType } from '../leave-config/leave-config.models';
import { LeaveTypeService } from '../leave-config/leave-config.service';
import { LeaveBalance, LeaveLedgerEntry } from './leave-balances.models';
import { LeaveBalanceService } from './leave-balances.service';

@Component({
  selector: 'his-hr-leave-balances-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Leave Balances</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Run Accrual</h2>
            <p class="master-data-page__empty">Posts any owed accrual (per the matched policy) for one employee, up to a given date.</p>
            <label class="master-data-page__field" for="accrue-employee">
              Employee <span aria-hidden="true">*</span>
              <p-select
                inputId="accrue-employee"
                [(ngModel)]="accrueEmployeeId"
                [ngModelOptions]="{ standalone: true }"
                [options]="employees()"
                optionLabel="fullName"
                optionValue="id"
                placeholder="Select employee..."
                [filter]="true"
                fluid
              />
            </label>
            <gl-input label="As Of Date" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="accrueAsOfDate" [ngModelOptions]="{ standalone: true }" />
            <div class="master-data-page__form-actions">
              <gl-button [loading]="accruing()" [disabled]="!accrueEmployeeId || !accrueAsOfDate" (pressed)="runAccrual()">Run Accrual</gl-button>
            </div>

            <h2 class="master-data-page__card-title">Manual Adjustment</h2>
            <label class="master-data-page__field" for="adjust-employee">
              Employee <span aria-hidden="true">*</span>
              <p-select
                inputId="adjust-employee"
                [(ngModel)]="adjustEmployeeId"
                [ngModelOptions]="{ standalone: true }"
                [options]="employees()"
                optionLabel="fullName"
                optionValue="id"
                placeholder="Select employee..."
                [filter]="true"
                fluid
              />
            </label>
            <label class="master-data-page__field" for="adjust-leave-type">
              Leave Type <span aria-hidden="true">*</span>
              <p-select
                inputId="adjust-leave-type"
                [(ngModel)]="adjustLeaveTypeId"
                [ngModelOptions]="{ standalone: true }"
                [options]="leaveTypes()"
                optionLabel="name"
                optionValue="id"
                placeholder="Select leave type..."
                fluid
              />
            </label>
            <div class="eval-page__row">
              <gl-input label="Policy Year" type="number" [(ngModel)]="adjustPolicyYear" [ngModelOptions]="{ standalone: true }" />
              <gl-input label="Signed Amount (+/-)" type="number" [(ngModel)]="adjustSignedAmount" [ngModelOptions]="{ standalone: true }" />
            </div>
            <gl-input label="Notes" [(ngModel)]="adjustNotes" [ngModelOptions]="{ standalone: true }" [required]="true" />
            <div class="master-data-page__form-actions">
              <gl-button [loading]="adjusting()" [disabled]="!adjustEmployeeId || !adjustLeaveTypeId || !adjustNotes" (pressed)="submitAdjustment()">
                Post Adjustment
              </gl-button>
            </div>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Balances</h2>

            <div class="eval-page__row">
              <label class="master-data-page__field" for="balance-filter-employee">
                Employee
                <p-select
                  inputId="balance-filter-employee"
                  [(ngModel)]="filterEmployeeId"
                  [ngModelOptions]="{ standalone: true }"
                  (ngModelChange)="loadBalances()"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="All employees"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-input label="Policy Year" type="number" [(ngModel)]="filterPolicyYear" [ngModelOptions]="{ standalone: true }" (ngModelChange)="loadBalances()" />
            </div>

            @if (balances().length === 0) {
              <p class="master-data-page__empty">No leave balances yet.</p>
            } @else {
              <div class="eval-page__list">
                @for (b of balances(); track b.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(b)">
                      <span>{{ b.employeeName }}</span>
                      <span>{{ b.leaveTypeName }} ({{ b.policyYear }})</span>
                      <span>Remaining: {{ b.remainingBalance }}</span>
                      <span class="eval-page__status-badge">Reserved {{ b.reservedToDate }} / Consumed {{ b.consumedToDate }}</span>
                    </button>

                    @if (expandedId() === b.id) {
                      <div class="eval-page__item-body">
                        <p>
                          Opening {{ b.openingBalance }} · Accrued {{ b.accruedToDate }} · Adjusted {{ b.adjustedToDate }} ·
                          Reserved {{ b.reservedToDate }} · Consumed {{ b.consumedToDate }} · Expired {{ b.expiredToDate }} ·
                          Encashed {{ b.encashedToDate }} · Remaining {{ b.remainingBalance }}
                        </p>

                        <h3>Ledger</h3>
                        <p-table [value]="ledgerEntries()" [rowHover]="true">
                          <ng-template #header>
                            <tr>
                              <th>Date</th>
                              <th>Type</th>
                              <th>Amount</th>
                              <th>Reference</th>
                              <th>Notes</th>
                            </tr>
                          </ng-template>
                          <ng-template #body let-entry>
                            <tr>
                              <td>{{ entry.effectiveDate }}</td>
                              <td>{{ entry.entryType }}</td>
                              <td>{{ entry.amount }}</td>
                              <td>{{ entry.referenceType ?? '—' }}</td>
                              <td>{{ entry.notes ?? '—' }}</td>
                            </tr>
                          </ng-template>
                          <ng-template #emptymessage>
                            <tr><td colspan="5" class="master-data-page__empty">No ledger entries.</td></tr>
                          </ng-template>
                        </p-table>
                      </div>
                    }
                  </div>
                }
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../oppe/oppe.page.scss',
})
export class LeaveBalancesPage {
  private readonly leaveBalanceService = inject(LeaveBalanceService);
  private readonly employeeService = inject(EmployeeService);
  private readonly leaveTypeService = inject(LeaveTypeService);
  private readonly toastService = inject(ToastService);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly leaveTypes = signal<LeaveType[]>([]);
  protected readonly balances = signal<LeaveBalance[]>([]);
  protected readonly ledgerEntries = signal<LeaveLedgerEntry[]>([]);
  protected readonly expandedId = signal<string | null>(null);
  protected readonly accruing = signal(false);
  protected readonly adjusting = signal(false);

  protected filterEmployeeId: string | null = null;
  protected filterPolicyYear: number | null = new Date().getFullYear();

  protected accrueEmployeeId: string | null = null;
  protected accrueAsOfDate = '';

  protected adjustEmployeeId: string | null = null;
  protected adjustLeaveTypeId: string | null = null;
  protected adjustPolicyYear = new Date().getFullYear();
  protected adjustSignedAmount = 0;
  protected adjustNotes = '';

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.leaveTypeService.list(false).subscribe((types) => this.leaveTypes.set([...types]));
    this.loadBalances();
  }

  protected loadBalances(): void {
    this.leaveBalanceService.list(this.filterEmployeeId, null, this.filterPolicyYear).subscribe((balances) => this.balances.set([...balances]));
    this.expandedId.set(null);
    this.ledgerEntries.set([]);
  }

  protected toggleExpanded(balance: LeaveBalance): void {
    if (this.expandedId() === balance.id) {
      this.expandedId.set(null);
      this.ledgerEntries.set([]);
      return;
    }

    this.expandedId.set(balance.id);
    this.leaveBalanceService
      .listLedger(balance.employeeId, balance.leaveTypeId, balance.policyYear)
      .subscribe((entries) => this.ledgerEntries.set([...entries]));
  }

  protected runAccrual(): void {
    if (!this.accrueEmployeeId || !this.accrueAsOfDate) {
      return;
    }

    this.accruing.set(true);

    this.leaveBalanceService.accrue(this.accrueEmployeeId, this.accrueAsOfDate).subscribe({
      next: (count) => {
        this.toastService.success(`Accrual run complete: ${count} leave type(s) updated.`);
        this.accruing.set(false);
        this.loadBalances();
      },
      error: () => {
        this.toastService.error('Failed to run accrual.');
        this.accruing.set(false);
      },
    });
  }

  protected submitAdjustment(): void {
    if (!this.adjustEmployeeId || !this.adjustLeaveTypeId || !this.adjustNotes) {
      return;
    }

    this.adjusting.set(true);

    this.leaveBalanceService.adjust(this.adjustEmployeeId, this.adjustLeaveTypeId, this.adjustPolicyYear, this.adjustSignedAmount, this.adjustNotes).subscribe({
      next: () => {
        this.toastService.success('Adjustment posted.');
        this.adjusting.set(false);
        this.adjustSignedAmount = 0;
        this.adjustNotes = '';
        this.loadBalances();
      },
      error: () => {
        this.toastService.error('Failed to post adjustment.');
        this.adjusting.set(false);
      },
    });
  }
}
