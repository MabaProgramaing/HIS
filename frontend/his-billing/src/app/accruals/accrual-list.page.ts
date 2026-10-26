import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent, ToastService,
  type AppError, localDateKey, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Company, CompanyService } from '../shared/company.service';
import { ACCRUAL_TYPES, Accrual, AccrualType } from './accrual.models';
import { AccrualService } from './accrual.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-accrual-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, DynamicFormComponent, FormsModule, BillingNavComponent, ButtonModule,
    DataTableCellDirective, DataTableComponent, DialogModule, InputTextModule, SelectModule, TagModule, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="accrual-page">
        <p-dialog [header]="'accruals.recordAccrual' | translate" [modal]="true" [(visible)]="createDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form class="accrual-page__form" (ngSubmit)="create()">
            <div class="accrual-page__row">
              <label class="accrual-page__field">
                {{ 'accruals.fiscalYear' | translate }} <span class="accrual-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalYears()" optionLabel="code" optionValue="id" [placeholder]="'accruals.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onSelectFiscalYear($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>
            <pf-dynamic-form [definition]="createDefinition()" [form]="createForm" />
            <div class="accrual-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="!createFormState.valid()" [label]="'accruals.recordAccrual' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="accruals()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'accruals.title' | translate"
          [description]="'accruals.subtitle' | translate"
          [rowActions]="rowActions()"
        >
          <p-button toolbar-actions [label]="'accruals.recordAccrual' | translate" icon="pi pi-plus" (onClick)="createDialogOpen.set(true)" />
          <ng-template glCell="status" let-row>
            <p-tag [severity]="row.status === 'Posted' ? 'success' : 'secondary'" [value]="('accruals.status.' + row.status) | translate" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './accrual-list.page.scss',
})
export class AccrualListPage {
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly accrualService = inject(AccrualService);
  private readonly companyService = inject(CompanyService);
  protected readonly createDialogOpen = signal(false);
  protected readonly companies = signal<Company[]>([]);
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);

  protected readonly accrualTypeOptions = computed(() => {
    this.translate.currentLang();
    return ACCRUAL_TYPES.map((value) => ({ value, label: this.translate.instant(`accruals.type.${value}`) as string }));
  });
  protected readonly accrualTypeFieldOptions = computed<readonly FieldOption[]>(() => this.accrualTypeOptions().map((o) => ({ id: o.value, label: o.label })));
  protected readonly accounts = signal<Account[]>([]);
  protected readonly accountOptions = computed<readonly FieldOption[]>(() => this.accounts().map((a) => ({ id: a.id, label: this.accountLabel(a) })));
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly fiscalPeriodOptions = computed<readonly FieldOption[]>(() => this.fiscalPeriods().map((p) => ({ id: p.id, label: p.name })));
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly accruals = signal<Accrual[]>([]);
  protected readonly creating = signal(false);

  /** Mirrored from the FormControl so the dynamic field labels below (which branch on it) can be reactive -- FormControl.value itself isn't a signal. */
  protected readonly accrualType = signal<AccrualType>('ExpenseAccrual');

  private static readonly CREATE_FIELDS: readonly FieldDefinition[] = [
    { key: 'type', fieldType: 'select', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'entryDate', fieldType: 'date', required: true },
    { key: 'accrualAccountId', fieldType: 'select', required: true },
    { key: 'recognitionAccountId', fieldType: 'select', required: true },
    { key: 'fiscalPeriodId', fieldType: 'select', required: true },
    { key: 'description', fieldType: 'text' },
    { key: 'companyId', fieldType: 'select' },
  ];

  protected readonly createForm = buildFormGroup({ id: 'accrual-create', fields: AccrualListPage.CREATE_FIELDS }, { type: 'ExpenseAccrual', entryDate: today() });
  protected readonly createFormState = trackFormInstanceState(this.createForm);

  protected readonly createDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const isRevenue = this.accrualType() === 'RevenueAccrual';
    const fields = [
      { ...AccrualListPage.CREATE_FIELDS[0], label: this.translate.instant('common.type'), props: { options: this.accrualTypeFieldOptions(), placeholder: this.translate.instant('accruals.selectType') } },
      { ...AccrualListPage.CREATE_FIELDS[1], label: this.translate.instant('common.amount') },
      { ...AccrualListPage.CREATE_FIELDS[2], label: this.translate.instant('accruals.entryDate') },
      {
        ...AccrualListPage.CREATE_FIELDS[3],
        label: this.translate.instant(isRevenue ? 'accruals.accruedRevenueReceivableAccount' : 'accruals.accruedExpensesPayableAccount'),
        props: { options: this.accountOptions(), placeholder: this.translate.instant('accruals.selectAccount') },
      },
      {
        ...AccrualListPage.CREATE_FIELDS[4],
        label: this.translate.instant(isRevenue ? 'accruals.revenueAccount' : 'accruals.expenseAccount'),
        props: { options: this.accountOptions(), placeholder: this.translate.instant('accruals.selectAccount') },
      },
      { ...AccrualListPage.CREATE_FIELDS[5], label: this.translate.instant('accruals.fiscalPeriod'), props: { options: this.fiscalPeriodOptions(), placeholder: this.translate.instant('accruals.selectPeriod') } },
      { ...AccrualListPage.CREATE_FIELDS[6], label: this.translate.instant('common.description') },
    ];

    if (this.activeCompanies().length > 0) {
      fields.push({ ...AccrualListPage.CREATE_FIELDS[7], label: this.translate.instant('accruals.company'), props: { options: this.activeCompanies().map((c) => ({ id: c.id, label: c.code })), showClear: true, placeholder: this.translate.instant('accruals.noCompany') } });
    }

    return { id: 'accrual-create', fields };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.createForm.controls['type'].valueChanges.subscribe((value) => this.accrualType.set(value as AccrualType));
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
    this.loadAccruals();
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected readonly columns = computed<DataTableColumn<Accrual>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('accruals.number'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.translate.instant('accruals.type.' + row.type) },
      { key: 'accrualAccount', header: this.translate.instant('accruals.accrualAccount'), cell: (row) => `${row.accrualAccountCode} -- ${row.accrualAccountName}` },
      { key: 'recognitionAccount', header: this.translate.instant('accruals.recognitionAccount'), cell: (row) => `${row.recognitionAccountCode} -- ${row.recognitionAccountName}` },
      { key: 'amount', header: this.translate.instant('common.amount'), cell: (row) => row.amount.toFixed(2) },
      { key: 'date', header: this.translate.instant('common.date'), cell: (row) => row.entryDate },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<Accrual>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-undo',
        label: this.translate.instant('accruals.reverse'),
        visible: (row) => row.status === 'Posted',
        onClick: (row) => this.reverse(row),
      },
    ];
  });

  protected onSelectFiscalYear(fiscalYearId: string | null): void {
    this.selectedFiscalYearId.set(fiscalYearId);
    this.createForm.controls['fiscalPeriodId'].setValue(null);

    if (fiscalYearId !== null) {
      this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.fiscalPeriods.set(periods));
    } else {
      this.fiscalPeriods.set([]);
    }
  }

  protected create(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (value.accrualAccountId === null || value.recognitionAccountId === null || value.amount === null || value.fiscalPeriodId === null) {
      return;
    }

    this.creating.set(true);

    this.accrualService
      .create(
        {
          type: value.type,
          accrualAccountId: value.accrualAccountId,
          recognitionAccountId: value.recognitionAccountId,
          amount: value.amount,
          fiscalPeriodId: value.fiscalPeriodId,
          entryDate: value.entryDate,
          description: value.description || null,
          companyId: value.companyId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.createDialogOpen.set(false);
          this.toastService.success(this.translate.instant('accruals.recorded'));
          this.createForm.reset({ type: 'ExpenseAccrual', accrualAccountId: null, recognitionAccountId: null, amount: null, fiscalPeriodId: null, entryDate: today(), description: '' });
          this.creating.set(false);
          this.loadAccruals();
        },
        error: (err: AppError) => {
          this.toastService.error(err.detail);
          this.creating.set(false);
        },
      });
  }

  protected async reverse(accrual: Accrual): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('accruals.reverseTitle'),
      message: this.translate.instant('accruals.reverseMessage', { number: accrual.number }),
      confirmLabel: this.translate.instant('accruals.reverse'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    const fiscalPeriodId = this.fiscalPeriods()[0]?.id ?? this.createForm.controls['fiscalPeriodId'].value;

    if (!fiscalPeriodId) {
      this.toastService.error(this.translate.instant('accruals.selectFiscalYearFirst'));
      return;
    }

    this.accrualService.reverse(accrual.id, { fiscalPeriodId, entryDate: today(), description: `Reversal of ${accrual.number}` }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('accruals.reversed'));
        this.loadAccruals();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  private loadAccruals(): void {
    this.accrualService.list().subscribe((accruals) => this.accruals.set(accruals));
  }
}
