import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EmployeeLoan, LOAN_TYPES } from './loans.models';
import { LoanService } from './loans.service';

@Component({
  selector: 'his-hr-loans-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Loans &amp; Advances</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Loan / Advance</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="loan-employee">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="loan-employee"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="loan-type">
                Loan Type
                <p-select
                  inputId="loan-type"
                  formControlName="loanType"
                  [options]="loanTypes"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input label="Principal" type="number" formControlName="principal" [required]="true" />
              <gl-input label="Interest Rate (%)" type="number" formControlName="interestRate" placeholder="optional" />
              <gl-input label="Number of Installments" type="number" formControlName="numberOfInstallments" [required]="true" />
              <gl-input label="Start Date" type="text" placeholder="YYYY-MM-DD" formControlName="startDate" [required]="true" />
              <gl-input label="Reason" formControlName="reason" placeholder="optional" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Request Loan</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Loans &amp; Advances</h2>

            <p-table [value]="loans()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Employee</th>
                  <th>Type</th>
                  <th>Principal</th>
                  <th>Balance</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-l>
                <tr (click)="open(l)" class="master-data-page__row">
                  <td>{{ l.employeeName }}</td>
                  <td>{{ l.loanType }}</td>
                  <td>{{ l.principal }}</td>
                  <td>{{ l.balance }}</td>
                  <td>{{ l.status }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="master-data-page__empty">No loans or advances yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class LoansPage {
  private readonly loanService = inject(LoanService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly loanTypes = [...LOAN_TYPES];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly loans = signal<EmployeeLoan[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    loanType: [0],
    principal: [0, Validators.required],
    interestRate: [null as number | null],
    numberOfInstallments: [1, Validators.required],
    startDate: ['', Validators.required],
    reason: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadLoans();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.creating.set(true);

    this.loanService.create({ ...value, employeeId: value.employeeId, reason: value.reason || null }, crypto.randomUUID()).subscribe({
      next: (id) => {
        this.toastService.success('Loan request created.');
        this.creating.set(false);
        this.router.navigate(['/loans', id]);
      },
      error: () => {
        this.toastService.error('Failed to create loan request.');
        this.creating.set(false);
      },
    });
  }

  protected open(loan: EmployeeLoan): void {
    this.router.navigate(['/loans', loan.id]);
  }

  private loadLoans(): void {
    this.loanService.list(null, null).subscribe((page) => this.loans.set([...page.items]));
  }
}
