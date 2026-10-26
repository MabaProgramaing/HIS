import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, ToastService, localDateKey, type DataTableColumn, type DataTableRowAction } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { TaxCode, TaxDirection, TaxGroup, TaxSummary, TaxTransaction } from './tax.models';
import { TaxService } from './tax.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-tax-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DataTableCellDirective,
    DataTableComponent,
    DecimalPipe,
    DialogModule,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="tax-page">
        <header class="tax-page__header">
          <div>
            <h1>{{ 'tax.title' | translate }}</h1>
            <p class="tax-page__subtitle">{{ 'tax.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'tax.newTaxCode' | translate" icon="pi pi-plus" (onClick)="createTaxCodeDialogOpen.set(true)" />
          <p-button [label]="'tax.recordTaxTransaction' | translate" icon="pi pi-plus" (onClick)="recordTransactionDialogOpen.set(true)" />
          <p-button [label]="'tax.newTaxGroup' | translate" icon="pi pi-plus" (onClick)="createTaxGroupDialogOpen.set(true)" />
          <p-button [label]="'tax.addTaxGroupMember' | translate" icon="pi pi-plus" (onClick)="addTaxGroupMemberDialogOpen.set(true)" />
        </header>

        <p-dialog [header]="'tax.newTaxCode' | translate" [modal]="true" [(visible)]="createTaxCodeDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form class="tax-page__form" (ngSubmit)="createTaxCode()">
            <pf-dynamic-form [definition]="createCodeDefinition()" [form]="createCodeForm" />
            <div class="tax-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creatingCode()" [disabled]="!createCodeFormState.valid()" [label]="'tax.createTaxCode' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-card [header]="'tax.taxCodes' | translate">
          @if (taxCodes().length === 0) {
            <div class="tax-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-percentage" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'tax.noTaxCodes' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'tax.createOneAbove' | translate }}</p>
            </div>
          } @else {
            <gl-data-table [items]="taxCodes()" [columns]="taxCodeColumns()" [lazy]="false" [rowKey]="'id'" [rowActions]="taxCodeRowActions()">
              <ng-template glCell="rate" let-taxCode>{{ taxCode.rate | number: '1.2-2' }}%</ng-template>
              <ng-template glCell="status" let-taxCode>
                <p-tag [severity]="taxCode.isActive ? 'success' : 'danger'" [value]="(taxCode.isActive ? 'common.active' : 'common.inactive') | translate" />
              </ng-template>
            </gl-data-table>
          }
        </p-card>

        <p-dialog [header]="'tax.recordTaxTransaction' | translate" [modal]="true" [(visible)]="recordTransactionDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form class="tax-page__form" (ngSubmit)="recordTransaction()">
            <pf-dynamic-form [definition]="transactionDefinition()" [form]="transactionForm" />
            <div class="tax-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="recording()" [disabled]="!transactionFormState.valid()" [label]="'tax.recordTransaction' | translate" severity="secondary" />
            </div>
          </form>
        </p-dialog>

        <p-card [header]="'tax.taxSummary' | translate">
          <div class="tax-page__row">
            <label class="tax-page__field">
              {{ 'tax.throughFiscalPeriod' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
              <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'tax.selectPeriod' | translate" [ngModel]="summaryPeriodId()" (ngModelChange)="onSummaryPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
          </div>

          @if (summary() !== null) {
            <div class="tax-page__summary">
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">{{ 'tax.outputTax' | translate }}</span>
                <span class="tax-page__stat-value">{{ summary()!.totalOutputTax | number: '1.2-2' }}</span>
              </div>
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">{{ 'tax.inputTax' | translate }}</span>
                <span class="tax-page__stat-value">{{ summary()!.totalInputTax | number: '1.2-2' }}</span>
              </div>
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">{{ 'tax.netTaxPayable' | translate }}</span>
                <span class="tax-page__stat-value">{{ summary()!.netTaxPayable | number: '1.2-2' }}</span>
              </div>
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">{{ 'tax.zeroRatedSales' | translate }}</span>
                <span class="tax-page__stat-value">{{ summary()!.zeroRatedOutputTaxable | number: '1.2-2' }}</span>
              </div>
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">{{ 'tax.zeroRatedPurchases' | translate }}</span>
                <span class="tax-page__stat-value">{{ summary()!.zeroRatedInputTaxable | number: '1.2-2' }}</span>
              </div>
            </div>
          }
        </p-card>

        <p-card [header]="'tax.taxTransactions' | translate">
          @if (transactions().length === 0) {
            <div class="tax-page__empty">
              <p class="billing-empty__subtitle">{{ 'tax.noTransactions' | translate }}</p>
            </div>
          } @else {
            <gl-data-table [items]="transactions()" [columns]="transactionColumns()" [lazy]="false" [rowKey]="'id'">
              <ng-template glCell="direction" let-transaction>
                <p-tag [severity]="transaction.direction === 'Output' ? 'info' : 'success'" [value]="('tax.directionValue.' + transaction.direction) | translate" />
              </ng-template>
              <ng-template glCell="taxableAmount" let-transaction>{{ transaction.taxableAmount | number: '1.2-2' }}</ng-template>
              <ng-template glCell="taxAmount" let-transaction>{{ transaction.taxAmount | number: '1.2-2' }}</ng-template>
            </gl-data-table>
          }
        </p-card>

        <p-dialog [header]="'tax.newTaxGroup' | translate" [modal]="true" [(visible)]="createTaxGroupDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <p class="tax-page__subtitle">{{ 'tax.groupHint' | translate }}</p>
          <form class="tax-page__form" (ngSubmit)="createTaxGroup()">
            <pf-dynamic-form [definition]="createGroupDefinition()" [form]="createGroupForm" />
            <div class="tax-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creatingGroup()" [disabled]="!createGroupFormState.valid()" [label]="'tax.addTaxGroup' | translate" severity="secondary" />
            </div>
          </form>
        </p-dialog>

        <p-dialog [header]="'tax.addTaxGroupMember' | translate" [modal]="true" [(visible)]="addTaxGroupMemberDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <p class="tax-page__subtitle">{{ 'tax.memberHint' | translate }}</p>
          <form class="tax-page__form" (ngSubmit)="addTaxGroupMember()">
            <pf-dynamic-form [definition]="addMemberDefinition()" [form]="addMemberForm" />
            <div class="tax-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="addingMember()" [disabled]="!addMemberFormState.valid()" [label]="'tax.addMember' | translate" severity="secondary" />
            </div>
          </form>
        </p-dialog>

        <p-card [header]="'tax.taxGroups' | translate">
          @if (taxGroups().length === 0) {
            <div class="tax-page__empty">
              <p class="billing-empty__subtitle">{{ 'tax.noTaxGroups' | translate }}</p>
            </div>
          } @else {
            <gl-data-table [items]="taxGroups()" [columns]="taxGroupColumns()" [lazy]="false" [rowKey]="'id'" [rowActions]="taxGroupRowActions()">
              <ng-template glCell="members" let-group>
                @for (member of group.members; track member.id) {
                  <p-tag [severity]="member.isCompound ? 'warn' : 'secondary'" [value]="member.taxCodeCode + ' (' + member.taxCodeRate + '%)' + (member.isCompound ? ' ' + ('tax.compound' | translate) : '')" />
                } @empty {
                  —
                }
              </ng-template>
              <ng-template glCell="status" let-group>
                <p-tag [severity]="group.isActive ? 'success' : 'secondary'" [value]="(group.isActive ? 'common.active' : 'common.inactive') | translate" />
              </ng-template>
            </gl-data-table>
          }
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './tax-list.page.scss',
})
export class TaxListPage {
  private readonly taxService = inject(TaxService);
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly createTaxCodeDialogOpen = signal(false);
  protected readonly recordTransactionDialogOpen = signal(false);
  protected readonly createTaxGroupDialogOpen = signal(false);
  protected readonly addTaxGroupMemberDialogOpen = signal(false);
  protected readonly directions = computed<{ label: string; value: TaxDirection }[]>(() => {
    this.translate.currentLang();
    return [
      { label: this.translate.instant('tax.directionOption.Output'), value: 'Output' },
      { label: this.translate.instant('tax.directionOption.Input'), value: 'Input' },
    ];
  });

  protected readonly taxCodes = signal<TaxCode[]>([]);
  protected readonly transactions = signal<TaxTransaction[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly summary = signal<TaxSummary | null>(null);
  protected readonly summaryPeriodId = signal<string | null>(null);
  protected readonly creatingCode = signal(false);
  protected readonly recording = signal(false);
  protected readonly taxGroups = signal<TaxGroup[]>([]);
  protected readonly creatingGroup = signal(false);
  protected readonly addingMember = signal(false);

  protected readonly activeTaxCodes = computed(() => this.taxCodes().filter((t) => t.isActive));
  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));

  protected readonly taxCodeColumns = computed<DataTableColumn<TaxCode>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'rate', header: this.translate.instant('tax.rate'), exportable: false },
      { key: 'effectiveFrom', header: this.translate.instant('tax.effectiveFrom'), cell: (row) => row.effectiveFrom },
      { key: 'effectiveTo', header: this.translate.instant('tax.effectiveTo'), cell: (row) => row.effectiveTo || '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly taxCodeRowActions = computed<DataTableRowAction<TaxCode>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'secondary' as const,
        visible: (row: TaxCode) => row.isActive,
        onClick: (row: TaxCode) => this.toggleActive(row),
      },
    ];
  });

  protected readonly transactionColumns = computed<DataTableColumn<TaxTransaction>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'transactionDate', header: this.translate.instant('common.date'), alwaysVisible: true, cell: (row) => row.transactionDate },
      { key: 'taxCodeCode', header: this.translate.instant('tax.taxCode'), cell: (row) => row.taxCodeCode },
      { key: 'direction', header: this.translate.instant('tax.direction'), exportable: false },
      { key: 'taxableAmount', header: this.translate.instant('tax.taxableAmount'), exportable: false },
      { key: 'taxAmount', header: this.translate.instant('tax.taxAmount'), exportable: false },
      { key: 'description', header: this.translate.instant('common.description'), cell: (row) => row.description || '—' },
    ];
  });

  protected readonly taxGroupColumns = computed<DataTableColumn<TaxGroup>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'members', header: this.translate.instant('tax.members'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly taxGroupRowActions = computed<DataTableRowAction<TaxGroup>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-sync',
        label: this.translate.instant('common.activate'),
        visible: (row: TaxGroup) => !row.isActive,
        onClick: (row: TaxGroup) => this.toggleGroupActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'secondary' as const,
        visible: (row: TaxGroup) => row.isActive,
        onClick: (row: TaxGroup) => this.toggleGroupActive(row),
      },
    ];
  });

  protected readonly taxCodeOptions = computed<readonly FieldOption[]>(() => this.activeTaxCodes().map((t) => ({ id: t.id, label: this.taxCodeLabel(t) })));
  protected readonly directionOptions = computed<readonly FieldOption[]>(() => this.directions().map((d) => ({ id: d.value, label: d.label })));
  protected readonly fiscalPeriodOptions = computed<readonly FieldOption[]>(() => this.fiscalPeriods().map((p) => ({ id: p.id, label: p.name })));
  protected readonly accountOptions = computed<readonly FieldOption[]>(() => this.postingAccounts().map((a) => ({ id: a.id, label: this.accountLabel(a) })));
  protected readonly taxGroupOptions = computed<readonly FieldOption[]>(() => this.taxGroups().map((g) => ({ id: g.id, label: g.code })));

  private static readonly CREATE_CODE_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'rate', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'effectiveFrom', fieldType: 'date', required: true },
    { key: 'effectiveTo', fieldType: 'date' },
  ];

  private static readonly TRANSACTION_FIELDS: readonly FieldDefinition[] = [
    { key: 'taxCodeId', fieldType: 'select', required: true },
    { key: 'direction', fieldType: 'select', required: true },
    { key: 'taxableAmount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'transactionDate', fieldType: 'date', required: true },
    { key: 'fiscalPeriodId', fieldType: 'select', required: true },
    { key: 'taxAccountId', fieldType: 'select', required: true },
    { key: 'offsetAccountId', fieldType: 'select', required: true },
  ];

  private static readonly CREATE_GROUP_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
  ];

  private static readonly ADD_MEMBER_FIELDS: readonly FieldDefinition[] = [
    { key: 'taxGroupId', fieldType: 'select', required: true },
    { key: 'taxCodeId', fieldType: 'select', required: true },
    { key: 'isCompound', fieldType: 'checkbox' },
  ];

  protected readonly createCodeForm = buildFormGroup({ id: 'tax-create-code', fields: TaxListPage.CREATE_CODE_FIELDS }, { effectiveFrom: today(), effectiveTo: '' });
  protected readonly transactionForm = buildFormGroup({ id: 'tax-transaction', fields: TaxListPage.TRANSACTION_FIELDS }, { transactionDate: today() });
  protected readonly createGroupForm = buildFormGroup({ id: 'tax-create-group', fields: TaxListPage.CREATE_GROUP_FIELDS });
  protected readonly addMemberForm = buildFormGroup({ id: 'tax-add-member', fields: TaxListPage.ADD_MEMBER_FIELDS }, { isCompound: false });

  protected readonly createCodeFormState = trackFormInstanceState(this.createCodeForm);
  protected readonly transactionFormState = trackFormInstanceState(this.transactionForm);
  protected readonly createGroupFormState = trackFormInstanceState(this.createGroupForm);
  protected readonly addMemberFormState = trackFormInstanceState(this.addMemberForm);

  protected readonly createCodeDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'tax-create-code',
      fields: [
        { ...TaxListPage.CREATE_CODE_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'VAT15' } },
        { ...TaxListPage.CREATE_CODE_FIELDS[1], label: this.translate.instant('common.name'), props: { placeholder: this.translate.instant('tax.namePlaceholder') } },
        { ...TaxListPage.CREATE_CODE_FIELDS[2], label: this.translate.instant('tax.ratePercent') },
        { ...TaxListPage.CREATE_CODE_FIELDS[3], label: this.translate.instant('tax.effectiveFrom') },
        { ...TaxListPage.CREATE_CODE_FIELDS[4], label: this.translate.instant('tax.effectiveTo') },
      ],
    };
  });

  protected readonly transactionDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'tax-transaction',
      fields: [
        { ...TaxListPage.TRANSACTION_FIELDS[0], label: this.translate.instant('tax.taxCode'), props: { options: this.taxCodeOptions(), placeholder: this.translate.instant('tax.selectTaxCode') } },
        { ...TaxListPage.TRANSACTION_FIELDS[1], label: this.translate.instant('tax.direction'), props: { options: this.directionOptions(), placeholder: this.translate.instant('tax.selectDirection') } },
        { ...TaxListPage.TRANSACTION_FIELDS[2], label: this.translate.instant('tax.taxableAmount') },
        { ...TaxListPage.TRANSACTION_FIELDS[3], label: this.translate.instant('tax.transactionDate') },
        { ...TaxListPage.TRANSACTION_FIELDS[4], label: this.translate.instant('tax.fiscalPeriod'), props: { options: this.fiscalPeriodOptions(), placeholder: this.translate.instant('tax.selectPeriod') } },
        { ...TaxListPage.TRANSACTION_FIELDS[5], label: this.translate.instant('tax.taxAccount'), props: { options: this.accountOptions(), filter: true, placeholder: this.translate.instant('tax.selectAccount') } },
        { ...TaxListPage.TRANSACTION_FIELDS[6], label: this.translate.instant('tax.offsetAccount'), props: { options: this.accountOptions(), filter: true, placeholder: this.translate.instant('tax.selectAccount') } },
      ],
    };
  });

  protected readonly createGroupDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'tax-create-group',
      fields: [
        { ...TaxListPage.CREATE_GROUP_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'COMBO' } },
        { ...TaxListPage.CREATE_GROUP_FIELDS[1], label: this.translate.instant('common.name') },
      ],
    };
  });

  protected readonly addMemberDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'tax-add-member',
      fields: [
        { ...TaxListPage.ADD_MEMBER_FIELDS[0], label: this.translate.instant('tax.taxGroup'), props: { options: this.taxGroupOptions(), placeholder: this.translate.instant('tax.selectGroup') } },
        { ...TaxListPage.ADD_MEMBER_FIELDS[1], label: this.translate.instant('tax.taxCode'), props: { options: this.taxCodeOptions(), placeholder: this.translate.instant('tax.selectTaxCode') } },
        { ...TaxListPage.ADD_MEMBER_FIELDS[2], label: this.translate.instant('tax.compoundLabel') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));

    this.loadTaxCodes();
    this.loadTransactions();
    this.loadTaxGroups();
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected taxCodeLabel(taxCode: TaxCode | undefined): string {
    return taxCode ? `${taxCode.code} -- ${taxCode.name} (${taxCode.rate}%)` : '';
  }

  protected onSummaryPeriodChange(fiscalPeriodId: string | null): void {
    this.summaryPeriodId.set(fiscalPeriodId);

    if (fiscalPeriodId === null) {
      this.summary.set(null);
      return;
    }

    this.taxService.summary(fiscalPeriodId).subscribe({
      next: (summary) => this.summary.set(summary),
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.loadSummaryFailed')),
    });
  }

  protected toggleActive(taxCode: TaxCode): void {
    this.taxService.setCodeActive(taxCode.id, false).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('tax.codeDeactivated'));
        this.loadTaxCodes();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.updateCodeFailed')),
    });
  }

  protected createTaxCode(): void {
    if (this.createCodeForm.invalid) {
      return;
    }

    const value = this.createCodeForm.getRawValue();

    if (value.rate === null) {
      return;
    }

    this.creatingCode.set(true);

    this.taxService
      .createCode({ code: value.code, name: value.name, rate: value.rate, effectiveFrom: value.effectiveFrom, effectiveTo: value.effectiveTo || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.createTaxCodeDialogOpen.set(false);
          this.toastService.success(this.translate.instant('tax.codeCreated'));
          this.createCodeForm.reset({ code: '', name: '', rate: null, effectiveFrom: today(), effectiveTo: '' });
          this.creatingCode.set(false);
          this.loadTaxCodes();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.createCodeFailed'));
          this.creatingCode.set(false);
        },
      });
  }

  protected recordTransaction(): void {
    if (this.transactionForm.invalid) {
      return;
    }

    const value = this.transactionForm.getRawValue();

    if (
      value.taxCodeId === null ||
      value.direction === null ||
      value.taxableAmount === null ||
      value.fiscalPeriodId === null ||
      value.taxAccountId === null ||
      value.offsetAccountId === null
    ) {
      return;
    }

    this.recording.set(true);

    this.taxService
      .recordTransaction(
        {
          taxCodeId: value.taxCodeId,
          direction: value.direction,
          transactionDate: value.transactionDate,
          taxableAmount: value.taxableAmount,
          fiscalPeriodId: value.fiscalPeriodId,
          taxAccountId: value.taxAccountId,
          offsetAccountId: value.offsetAccountId,
          description: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.recordTransactionDialogOpen.set(false);
          this.toastService.success(this.translate.instant('tax.transactionRecorded'));
          this.transactionForm.reset({
            taxCodeId: null,
            direction: null,
            taxableAmount: null,
            transactionDate: today(),
            fiscalPeriodId: null,
            taxAccountId: null,
            offsetAccountId: null,
          });
          this.recording.set(false);
          this.loadTransactions();
          const summaryPeriodId = this.summaryPeriodId();
          if (summaryPeriodId !== null) {
            this.onSummaryPeriodChange(summaryPeriodId);
          }
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.recordTransactionFailed'));
          this.recording.set(false);
        },
      });
  }

  protected createTaxGroup(): void {
    if (this.createGroupForm.invalid) {
      return;
    }

    const value = this.createGroupForm.getRawValue();
    this.creatingGroup.set(true);

    this.taxService.createGroup({ code: value.code, name: value.name }, crypto.randomUUID()).subscribe({
      next: () => {
        this.createTaxGroupDialogOpen.set(false);
        this.toastService.success(this.translate.instant('tax.groupCreated'));
        this.createGroupForm.reset({ code: '', name: '' });
        this.creatingGroup.set(false);
        this.loadTaxGroups();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.createGroupFailed'));
        this.creatingGroup.set(false);
      },
    });
  }

  protected addTaxGroupMember(): void {
    if (this.addMemberForm.invalid) {
      return;
    }

    const value = this.addMemberForm.getRawValue();

    if (value.taxGroupId === null || value.taxCodeId === null) {
      return;
    }

    this.addingMember.set(true);

    this.taxService.addGroupMember(value.taxGroupId, { taxCodeId: value.taxCodeId, isCompound: value.isCompound }, crypto.randomUUID()).subscribe({
      next: () => {
        this.addTaxGroupMemberDialogOpen.set(false);
        this.toastService.success(this.translate.instant('tax.memberAdded'));
        this.addMemberForm.reset({ taxGroupId: null, taxCodeId: null, isCompound: false });
        this.addingMember.set(false);
        this.loadTaxGroups();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.addMemberFailed'));
        this.addingMember.set(false);
      },
    });
  }

  protected toggleGroupActive(group: TaxGroup): void {
    this.taxService.setGroupActive(group.id, !group.isActive).subscribe({
      next: () => {
        this.toastService.success(group.isActive ? this.translate.instant('tax.groupDeactivated') : this.translate.instant('tax.groupActivated'));
        this.loadTaxGroups();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.updateGroupFailed')),
    });
  }

  private loadTaxCodes(): void {
    this.taxService.listCodes(true).subscribe((taxCodes) => this.taxCodes.set(taxCodes));
  }

  private loadTransactions(): void {
    this.taxService.listTransactions().subscribe((transactions) => this.transactions.set(transactions));
  }

  private loadTaxGroups(): void {
    this.taxService.listGroups(true).subscribe((taxGroups) => this.taxGroups.set(taxGroups));
  }
}
