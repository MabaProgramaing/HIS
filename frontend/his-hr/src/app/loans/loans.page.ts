import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EmployeeLoan, LOAN_STATUSES, LOAN_TYPES } from './loans.models';
import { LoanService } from './loans.service';

@Component({
  selector: 'his-hr-loans-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'loans.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'loans.list.newSectionTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="loan-employee">
                {{ 'loans.list.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="loan-employee"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'loans.list.selectEmployeePlaceholder' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="loan-type">
                {{ 'loans.list.loanType' | translate }}
                <p-select
                  inputId="loan-type"
                  formControlName="loanType"
                  [options]="loanTypes()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input [label]="'loans.list.principal' | translate" type="number" formControlName="principal" [required]="true" />
              <gl-input
                [label]="'loans.list.interestRate' | translate"
                type="number"
                formControlName="interestRate"
                [placeholder]="'loans.list.optionalPlaceholder' | translate"
              />
              <gl-input [label]="'loans.list.numberOfInstallments' | translate" type="number" formControlName="numberOfInstallments" [required]="true" />
              <gl-input [label]="'loans.list.startDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="startDate" [required]="true" />
              <gl-input [label]="'loans.list.reason' | translate" formControlName="reason" [placeholder]="'loans.list.optionalPlaceholder' | translate" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'loans.list.requestLoan' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'loans.list.title' | translate }}</h2>

            <p-table [value]="loans()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'loans.list.employee' | translate }}</th>
                  <th>{{ 'common.type' | translate }}</th>
                  <th>{{ 'loans.list.principal' | translate }}</th>
                  <th>{{ 'loans.list.balance' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-l>
                <tr (click)="open(l)" class="master-data-page__row">
                  <td>{{ l.employeeName }}</td>
                  <td>{{ typeLabels()[l.loanType] ?? l.loanType }}</td>
                  <td>{{ l.principal }}</td>
                  <td>{{ l.balance }}</td>
                  <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(l.status)">{{ statusLabels()[l.status] ?? l.status }}</span></td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="master-data-page__empty">{{ 'loans.list.noResults' | translate }}</td></tr>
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
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly loanTypes = computed(() => {
    this.translate.currentLang();
    return LOAN_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`loans.types.${t.translationKey}`) }));
  });
  protected readonly typeLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(LOAN_TYPES.map((t) => [t.name, this.translate.instant(`loans.types.${t.translationKey}`)]));
  });
  protected readonly statusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(LOAN_STATUSES.map((s) => [s.name, this.translate.instant(`loans.statuses.${s.translationKey}`)]));
  });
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
        this.toastService.success(this.translate.instant('loans.toast.created'));
        this.creating.set(false);
        this.router.navigate(['/loans', id]);
      },
      error: () => {
        this.toastService.error(this.translate.instant('loans.toast.createFailed'));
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
