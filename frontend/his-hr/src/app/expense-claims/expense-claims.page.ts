import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, DataTableComponent, statusBadgeTone, ToastService, type DataTableColumn } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EXPENSE_CLAIM_STATUSES, EXPENSE_REIMBURSEMENT_STATUSES, ExpenseClaim } from './expense-claims.models';
import { ExpenseClaimService } from './expense-claims.service';

@Component({
  selector: 'his-hr-expense-claims-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, DataTableComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'expenseClaims.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'expenseClaims.list.newSectionTitle' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'expenseClaims.list.createClaim' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="claims()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'expenseClaims.list.listSectionTitle' | translate"
              (rowClick)="open($event)"
            />
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class ExpenseClaimsPage {
  private readonly claimService = inject(ExpenseClaimService);
  private readonly employeeService = inject(EmployeeService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: `${e.employeeNumber} — ${e.fullName}` })));
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly costCenterFieldOptions = computed<readonly FieldOption[]>(() => this.costCenters().map((c) => ({ id: c.id, label: c.name })));
  protected readonly claims = signal<ExpenseClaim[]>([]);
  protected readonly creating = signal(false);

  protected readonly statusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(EXPENSE_CLAIM_STATUSES.map((s) => [s.name, this.translate.instant(`expenseClaims.statuses.${s.translationKey}`)]));
  });
  protected readonly reimbursementStatusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(
      EXPENSE_REIMBURSEMENT_STATUSES.map((s) => [s.name, this.translate.instant(`expenseClaims.reimbursementStatuses.${s.translationKey}`)]),
    );
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'claimNumber', fieldType: 'text', required: true },
    { key: 'currency', fieldType: 'text', required: true, validators: [Validators.minLength(3), Validators.maxLength(3)] },
    { key: 'costCenterId', fieldType: 'select' },
  ];

  protected readonly form = buildFormGroup({ id: 'expense-claim', fields: ExpenseClaimsPage.FIELDS }, { claimNumber: `CLAIM-${Date.now()}`, currency: 'USD' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'expense-claim',
      fields: [
        { ...ExpenseClaimsPage.FIELDS[0], label: this.translate.instant('expenseClaims.list.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('expenseClaims.list.selectEmployeePlaceholder') } },
        { ...ExpenseClaimsPage.FIELDS[1], label: this.translate.instant('expenseClaims.list.claimNumber') },
        { ...ExpenseClaimsPage.FIELDS[2], label: this.translate.instant('expenseClaims.list.currency'), props: { placeholder: 'e.g. USD' } },
        { ...ExpenseClaimsPage.FIELDS[3], label: this.translate.instant('expenseClaims.list.costCenterOptional'), props: { options: this.costCenterFieldOptions(), showClear: true, placeholder: this.translate.instant('expenseClaims.list.none') } },
      ],
    };
  });

  protected readonly columns = computed<DataTableColumn<ExpenseClaim>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'claimNumber', header: this.translate.instant('expenseClaims.list.claimNumber'), alwaysVisible: true, cell: (row) => row.claimNumber },
      { key: 'employee', header: this.translate.instant('expenseClaims.list.employee'), cell: (row) => row.employeeName },
      { key: 'total', header: this.translate.instant('expenseClaims.list.total'), cell: (row) => `${row.totalAmount} ${row.currency}` },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.statusLabels()[row.status] ?? row.status, tone: (row) => statusBadgeTone(row.status) },
      { key: 'reimbursement', header: this.translate.instant('expenseClaims.list.reimbursement'), cell: (row) => this.reimbursementStatusLabels()[row.reimbursementStatus] ?? row.reimbursementStatus },
    ];
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.costCenterService.list(null, null, false, 1, 200).subscribe((page) => this.costCenters.set([...page.items]));
    this.loadClaims();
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

    this.claimService.create({ ...value, employeeId: value.employeeId }, crypto.randomUUID()).subscribe({
      next: (id) => {
        this.toastService.success(this.translate.instant('expenseClaims.toast.created'));
        this.creating.set(false);
        this.router.navigate(['/expense-claims', id]);
      },
      error: () => {
        this.toastService.error(this.translate.instant('expenseClaims.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected open(claim: ExpenseClaim): void {
    this.router.navigate(['/expense-claims', claim.id]);
  }

  private loadClaims(): void {
    this.claimService.list(null, null).subscribe((page) => this.claims.set([...page.items]));
  }
}
