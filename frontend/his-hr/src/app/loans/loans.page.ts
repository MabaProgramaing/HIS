import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EmployeeLoan, LOAN_STATUSES, LOAN_TYPES } from './loans.models';
import { LoanService } from './loans.service';

@Component({
  selector: 'his-hr-loans-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DynamicFormComponent,
    DataTableCellDirective, DataTableComponent, HrNavComponent, TranslatePipe,
  ],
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

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'loans.list.requestLoan' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <gl-data-table
            [items]="loans()"
            [columns]="columns()"
            [lazy]="false"
            [clickableRows]="true"
            [rowKey]="'id'"
            [title]="'loans.list.title' | translate"
            (rowClick)="open($event)"
          >
            <ng-template glCell="status" let-l>
              <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(l.status)">{{ statusLabels()[l.status] ?? l.status }}</span>
            </ng-template>
          </gl-data-table>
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
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly loanTypes = computed(() => {
    this.translate.currentLang();
    return LOAN_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`loans.types.${t.translationKey}`) }));
  });
  protected readonly loanTypeFieldOptions = computed<readonly FieldOption[]>(() => this.loanTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly typeLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(LOAN_TYPES.map((t) => [t.name, this.translate.instant(`loans.types.${t.translationKey}`)]));
  });
  protected readonly statusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(LOAN_STATUSES.map((s) => [s.name, this.translate.instant(`loans.statuses.${s.translationKey}`)]));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: `${e.employeeNumber} — ${e.fullName}` })));
  protected readonly loans = signal<EmployeeLoan[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<EmployeeLoan>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('loans.list.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.typeLabels()[row.loanType] ?? row.loanType },
      { key: 'principal', header: this.translate.instant('loans.list.principal'), cell: (row) => String(row.principal) },
      { key: 'balance', header: this.translate.instant('loans.list.balance'), cell: (row) => String(row.balance) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'loanType', fieldType: 'select' },
    { key: 'principal', fieldType: 'number', required: true },
    { key: 'interestRate', fieldType: 'number' },
    { key: 'numberOfInstallments', fieldType: 'number', required: true },
    { key: 'startDate', fieldType: 'date', required: true },
    { key: 'reason', fieldType: 'textarea' },
  ];

  protected readonly form = buildFormGroup({ id: 'loan', fields: LoansPage.FIELDS }, { loanType: '0', principal: 0, numberOfInstallments: 1 });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'loan',
      fields: [
        { ...LoansPage.FIELDS[0], label: this.translate.instant('loans.list.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('loans.list.selectEmployeePlaceholder') } },
        { ...LoansPage.FIELDS[1], label: this.translate.instant('loans.list.loanType'), props: { options: this.loanTypeFieldOptions() } },
        { ...LoansPage.FIELDS[2], label: this.translate.instant('loans.list.principal') },
        { ...LoansPage.FIELDS[3], label: this.translate.instant('loans.list.interestRate'), props: { placeholder: this.translate.instant('loans.list.optionalPlaceholder') } },
        { ...LoansPage.FIELDS[4], label: this.translate.instant('loans.list.numberOfInstallments') },
        { ...LoansPage.FIELDS[5], label: this.translate.instant('loans.list.startDate') },
        { ...LoansPage.FIELDS[6], label: this.translate.instant('loans.list.reason'), props: { placeholder: this.translate.instant('loans.list.optionalPlaceholder') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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

    this.loanService
      .create({ ...value, employeeId: value.employeeId, loanType: Number(value.loanType), reason: value.reason || null }, crypto.randomUUID())
      .subscribe({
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
