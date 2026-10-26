import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, ToastService, type AppError,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { Branch } from '../branches/branch.models';
import { BranchService } from '../branches/branch.service';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { Department } from '../departments/department.models';
import { DepartmentService } from '../departments/department.service';
import { Project } from '../projects/project.models';
import { ProjectService } from '../projects/project.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Budget, BudgetLine, BudgetVersionKind, BudgetVsActualLine } from './budget.models';
import { BudgetService } from './budget.service';

@Component({
  selector: 'his-billing-budget-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    InputTextModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="bud-page">
        <p-dialog [header]="'budgets.newBudget' | translate" [modal]="true" [(visible)]="createBudgetDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form (ngSubmit)="createBudget()" class="bud-page__form">
            <pf-dynamic-form [definition]="createDefinition()" [form]="createForm" />
            <div class="bud-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="!createFormState.valid()" [label]="'budgets.createBudget' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="budgets()"
          [columns]="budgetColumns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'budgets.title' | translate"
          [description]="'budgets.subtitle' | translate"
          [clickableRows]="true"
          [rowActions]="budgetRowActions()"
          (rowClick)="onSelectBudget($event)"
        >
          <p-button toolbar-actions [label]="'budgets.newBudget' | translate" icon="pi pi-plus" (onClick)="createBudgetDialogOpen.set(true)" />
          <ng-template glCell="version" let-budget>
            <p-tag [severity]="versionSeverity(budget)" [value]="('budgets.versionKind.' + budget.version) | translate" />
            @if (budget.isSuperseded) {
              <span class="bud-page__hint">{{ 'budgets.replacedByRevision' | translate }}</span>
            }
            @if (budget.sourceBudgetId) {
              <span class="bud-page__hint">{{ 'budgets.fromSource' | translate: { code: sourceCode(budget) } }}</span>
            }
          </ng-template>
        </gl-data-table>

        @if (selectedBudget() !== null) {
          <div class="billing-actions-row">
            <p-button [label]="'budgets.addLineHeader' | translate: { code: selectedBudget()!.code }" icon="pi pi-plus" (onClick)="addLineDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'budgets.addLineHeader' | translate: { code: selectedBudget()!.code }" [modal]="true" [(visible)]="addLineDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form (ngSubmit)="addLine()" class="bud-page__form">
              <pf-dynamic-form [definition]="lineDefinition()" [form]="lineForm" />
              <div class="bud-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="addingLine()" [disabled]="!lineFormState.valid()" [label]="'budgets.addLine' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <gl-data-table
            [items]="lines()"
            [columns]="lineColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'budgets.linesHeader' | translate: { code: selectedBudget()!.code }"
            [description]="isEditable(selectedBudget()!) ? null : ('budgets.originalFixedHint' | translate)"
            [rowActions]="isEditable(selectedBudget()!) ? lineRowActions() : []"
          >
            <ng-template glCell="budgetedAmount" let-line>
              @if (isEditable(selectedBudget()!)) {
                <input
                  pInputText
                  type="number"
                  min="0.01"
                  step="0.01"
                  class="bud-page__inline-amount"
                  [value]="editedAmount(line)"
                  (input)="onAmountEdited(line.id, $any($event.target).value)"
                />
              } @else {
                {{ line.budgetedAmount | number: '1.2-2' }}
              }
            </ng-template>
          </gl-data-table>

          <p-card [header]="'budgets.vsActualHeader' | translate: { code: selectedBudget()!.code }">
            <div class="bud-page__row">
              <label class="bud-page__field">
                {{ 'budgets.throughFiscalPeriod' | translate }} <span class="bud-page__required" aria-hidden="true">*</span>
                <p-select [options]="lineFiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'budgets.selectPeriod' | translate" [ngModel]="vsActualPeriodId()" (ngModelChange)="onVsActualPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>

            <gl-data-table [items]="vsActualLines()" [columns]="vsActualColumns()" [lazy]="false" [rowKey]="'accountId'">
              <ng-template glCell="variance" let-line>
                <span [class.bud-page__over]="line.varianceAmount < 0">{{ line.varianceAmount | number: '1.2-2' }}</span>
              </ng-template>
              <ng-template glCell="variancePercent" let-line>
                @if (line.variancePercentage !== null) {
                  <span [class.bud-page__over]="line.variancePercentage < 0">{{ line.variancePercentage | number: '1.2-2' }}%</span>
                } @else {
                  —
                }
              </ng-template>
            </gl-data-table>
          </p-card>
        }
      </div>

      <p-dialog
        [header]="(versionTarget()?.kind === 'Forecast' ? 'budgets.newForecast' : 'budgets.newRevision') | translate"
        [modal]="true"
        [visible]="versionTarget() !== null"
        (visibleChange)="!$event && closeVersion()"
        [style]="{ width: '30rem' }"
      >
        @if (versionTarget(); as target) {
          <p class="bud-page__dialog-note">
            @if (target.kind === 'Revised') {
              {{ 'budgets.revisionNote' | translate: { code: target.budget.code } }}
            } @else {
              {{ 'budgets.forecastNote' | translate: { code: target.budget.code } }}
            }
          </p>
          <label class="bud-page__field">
            {{ 'common.code' | translate }} <span class="bud-page__required" aria-hidden="true">*</span>
            <input pInputText [value]="versionCode()" (input)="versionCode.set($any($event.target).value)" />
          </label>
          <label class="bud-page__field">
            {{ 'common.name' | translate }} <span class="bud-page__required" aria-hidden="true">*</span>
            <input pInputText [value]="versionName()" (input)="versionName.set($any($event.target).value)" />
          </label>
          <div class="bud-page__form-actions">
            <p-button severity="secondary" [outlined]="true" [label]="'common.cancel' | translate" (onClick)="closeVersion()" />
            <p-button [label]="'budgets.create' | translate" [disabled]="!versionCode().trim() || !versionName().trim()" [loading]="creatingVersion()" (onClick)="confirmVersion()" />
          </div>
        }
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './budget-list.page.scss',
})
export class BudgetListPage {
  private readonly budgetService = inject(BudgetService);
  private readonly accountService = inject(AccountService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly departmentService = inject(DepartmentService);
  private readonly branchService = inject(BranchService);
  private readonly projectService = inject(ProjectService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly createBudgetDialogOpen = signal(false);
  protected readonly addLineDialogOpen = signal(false);
  protected readonly budgets = signal<Budget[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly departments = signal<Department[]>([]);
  protected readonly branches = signal<Branch[]>([]);
  protected readonly projects = signal<Project[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly lineFiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedBudget = signal<Budget | null>(null);
  protected readonly lines = signal<BudgetLine[]>([]);
  protected readonly vsActualLines = signal<BudgetVsActualLine[]>([]);
  protected readonly vsActualPeriodId = signal<string | null>(null);
  protected readonly creating = signal(false);
  protected readonly addingLine = signal(false);

  protected readonly versionTarget = signal<{ budget: Budget; kind: BudgetVersionKind } | null>(null);
  protected readonly versionCode = signal('');
  protected readonly versionName = signal('');
  protected readonly creatingVersion = signal(false);

  /** Pending, unsaved amount edits, keyed by line id, while a revision or forecast's lines are being changed. */
  private readonly pendingAmounts = signal<Record<string, string>>({});

  protected readonly postingAccounts = () => this.accounts().filter((a) => a.isPostingAccount);

  protected readonly fiscalYearOptions = computed<readonly FieldOption[]>(() => this.fiscalYears().map((y) => ({ id: y.id, label: y.code })));
  protected readonly postingAccountOptions = computed<readonly FieldOption[]>(() => this.postingAccounts().map((a) => ({ id: a.id, label: this.accountLabel(a) })));
  protected readonly costCenterOptions = computed<readonly FieldOption[]>(() => this.costCenters().map((c) => ({ id: c.id, label: c.code })));
  protected readonly departmentOptions = computed<readonly FieldOption[]>(() => this.departments().map((d) => ({ id: d.id, label: d.code })));
  protected readonly branchOptions = computed<readonly FieldOption[]>(() => this.branches().map((b) => ({ id: b.id, label: b.code })));
  protected readonly projectOptions = computed<readonly FieldOption[]>(() => this.projects().map((p) => ({ id: p.id, label: p.code })));
  protected readonly lineFiscalPeriodOptions = computed<readonly FieldOption[]>(() => this.lineFiscalPeriods().map((p) => ({ id: p.id, label: p.name })));

  private static readonly CREATE_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'fiscalYearId', fieldType: 'select', required: true },
  ];

  protected readonly createForm = buildFormGroup({ id: 'budget-create', fields: BudgetListPage.CREATE_FIELDS });
  protected readonly createFormState = trackFormInstanceState(this.createForm);

  protected readonly createDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'budget-create',
      fields: [
        { ...BudgetListPage.CREATE_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'BUD-2026' } },
        { ...BudgetListPage.CREATE_FIELDS[1], label: this.translate.instant('common.name'), props: { placeholder: this.translate.instant('budgets.namePlaceholder') } },
        { ...BudgetListPage.CREATE_FIELDS[2], label: this.translate.instant('budgets.fiscalYear'), props: { options: this.fiscalYearOptions(), placeholder: this.translate.instant('budgets.selectYear') } },
      ],
    };
  });

  private static readonly LINE_FIELDS: readonly FieldDefinition[] = [
    { key: 'accountId', fieldType: 'select', required: true },
    { key: 'costCenterId', fieldType: 'select' },
    { key: 'departmentId', fieldType: 'select' },
    { key: 'branchId', fieldType: 'select' },
    { key: 'projectId', fieldType: 'select' },
    { key: 'fiscalPeriodId', fieldType: 'select', required: true },
    { key: 'budgetedAmount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
  ];

  protected readonly lineForm = buildFormGroup({ id: 'budget-line', fields: BudgetListPage.LINE_FIELDS });
  protected readonly lineFormState = trackFormInstanceState(this.lineForm);

  protected readonly lineDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'budget-line',
      fields: [
        { ...BudgetListPage.LINE_FIELDS[0], label: this.translate.instant('common.account'), props: { options: this.postingAccountOptions(), filter: true, placeholder: this.translate.instant('budgets.selectAccount') } },
        { ...BudgetListPage.LINE_FIELDS[1], label: this.translate.instant('budgets.costCenter'), props: { options: this.costCenterOptions(), showClear: true, placeholder: this.translate.instant('budgets.none') } },
        { ...BudgetListPage.LINE_FIELDS[2], label: this.translate.instant('budgets.department'), props: { options: this.departmentOptions(), showClear: true, placeholder: this.translate.instant('budgets.none') } },
        { ...BudgetListPage.LINE_FIELDS[3], label: this.translate.instant('common.branch'), props: { options: this.branchOptions(), showClear: true, placeholder: this.translate.instant('budgets.none') } },
        { ...BudgetListPage.LINE_FIELDS[4], label: this.translate.instant('budgets.project'), props: { options: this.projectOptions(), showClear: true, placeholder: this.translate.instant('budgets.none') } },
        { ...BudgetListPage.LINE_FIELDS[5], label: this.translate.instant('budgets.fiscalPeriod'), props: { options: this.lineFiscalPeriodOptions(), placeholder: this.translate.instant('budgets.selectPeriod') } },
        { ...BudgetListPage.LINE_FIELDS[6], label: this.translate.instant('budgets.budgetedAmount'), props: { min: 0.01, step: 0.01 } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.createForm.controls['fiscalYearId'].valueChanges.subscribe((fiscalYearId) => this.onCreateFormFiscalYearChange(fiscalYearId));
    this.loadBudgets();
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.costCenterService.list(false).subscribe((costCenters) => this.costCenters.set(costCenters));
    this.departmentService.list(false).subscribe((departments) => this.departments.set(departments));
    this.branchService.list(false).subscribe((branches) => this.branches.set(branches));
    this.projectService.list(false).subscribe((projects) => this.projects.set(projects));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected readonly budgetColumns = computed<DataTableColumn<Budget>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'fiscalYear', header: this.translate.instant('budgets.fiscalYear'), cell: (row) => row.fiscalYearCode },
      { key: 'version', header: this.translate.instant('budgets.version'), exportable: false },
      { key: 'controls', header: this.translate.instant('budgets.controlsSpending'), cell: (row) => this.translate.instant(row.isControlling ? 'common.yes' : 'common.no') },
    ];
  });

  protected readonly budgetRowActions = computed<DataTableRowAction<Budget>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('budgets.revise'),
        disabled: (row) => row.version === 'Forecast' || row.isSuperseded,
        onClick: (row) => this.openVersion(row, 'Revised'),
      },
      {
        icon: 'pi pi-chart-line',
        label: this.translate.instant('budgets.forecast'),
        disabled: (row) => row.version === 'Forecast',
        onClick: (row) => this.openVersion(row, 'Forecast'),
      },
    ];
  });

  protected readonly lineColumns = computed<DataTableColumn<BudgetLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'period', header: this.translate.instant('budgets.period'), alwaysVisible: true, cell: (row) => row.fiscalPeriodName },
      { key: 'account', header: this.translate.instant('common.account'), cell: (row) => row.accountCode },
      { key: 'costCenter', header: this.translate.instant('budgets.costCenter'), cell: (row) => row.costCenterCode || '—' },
      { key: 'department', header: this.translate.instant('budgets.department'), cell: (row) => row.departmentCode || '—' },
      { key: 'branch', header: this.translate.instant('common.branch'), cell: (row) => row.branchCode || '—' },
      { key: 'project', header: this.translate.instant('budgets.project'), cell: (row) => row.projectCode || '—' },
      { key: 'budgetedAmount', header: this.translate.instant('budgets.budgeted'), exportable: false },
    ];
  });

  protected readonly lineRowActions = computed<DataTableRowAction<BudgetLine>[]>(() => {
    this.translate.currentLang();
    this.pendingAmounts();
    return [
      {
        icon: 'pi pi-check',
        label: this.translate.instant('common.save'),
        visible: (row) => this.hasPendingEdit(row),
        onClick: (row) => this.saveAmount(row),
      },
      {
        icon: 'pi pi-trash',
        label: this.translate.instant('common.remove'),
        severity: 'danger',
        onClick: (row) => this.removeLine(row),
      },
    ];
  });

  protected versionSeverity(budget: Budget): 'success' | 'warn' | 'secondary' {
    if (budget.isSuperseded) {
      return 'secondary';
    }
    return budget.version === 'Forecast' ? 'warn' : 'success';
  }

  protected sourceCode(budget: Budget): string {
    return this.budgets().find((b) => b.id === budget.sourceBudgetId)?.code ?? '?';
  }

  protected isEditable(budget: Budget): boolean {
    return budget.version !== 'Original';
  }

  protected editedAmount(line: BudgetLine): string {
    return this.pendingAmounts()[line.id] ?? String(line.budgetedAmount);
  }

  protected hasPendingEdit(line: BudgetLine): boolean {
    const pending = this.pendingAmounts()[line.id];
    return pending !== undefined && pending.trim() !== '' && Number(pending) !== line.budgetedAmount;
  }

  protected onAmountEdited(lineId: string, value: string): void {
    this.pendingAmounts.update((current) => ({ ...current, [lineId]: value }));
  }

  protected saveAmount(line: BudgetLine): void {
    const budget = this.selectedBudget();
    const pending = this.pendingAmounts()[line.id];

    if (!budget || pending === undefined || !(Number(pending) > 0)) {
      return;
    }

    this.budgetService.setLineAmount(budget.id, line.id, Number(pending)).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('budgets.lineUpdated'));
        this.pendingAmounts.update((current) => {
          const { [line.id]: _removed, ...rest } = current;
          return rest;
        });
        this.loadLines(budget.id);
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected removeLine(line: BudgetLine): void {
    const budget = this.selectedBudget();

    if (!budget) {
      return;
    }

    this.budgetService.removeLine(budget.id, line.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('budgets.lineRemoved'));
        this.loadLines(budget.id);
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected openVersion(budget: Budget, kind: BudgetVersionKind): void {
    this.versionCode.set('');
    this.versionName.set('');
    this.versionTarget.set({ budget, kind });
  }

  protected closeVersion(): void {
    this.versionTarget.set(null);
  }

  protected confirmVersion(): void {
    const target = this.versionTarget();
    const code = this.versionCode().trim();
    const name = this.versionName().trim();

    if (!target || !code || !name || target.kind === 'Original') {
      return;
    }

    this.creatingVersion.set(true);

    this.budgetService.createVersion(target.budget.id, { version: target.kind, code, name }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(target.kind === 'Revised' ? 'budgets.revisionCreated' : 'budgets.forecastCreated'));
        this.creatingVersion.set(false);
        this.closeVersion();
        this.loadBudgets();
      },
      error: (err: AppError) => {
        this.toastService.error(err.detail);
        this.creatingVersion.set(false);
      },
    });
  }

  protected onCreateFormFiscalYearChange(fiscalYearId: string | null): void {
    if (fiscalYearId === null) {
      return;
    }
    this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.lineFiscalPeriods.set(periods));
  }

  protected onSelectBudget(budget: Budget): void {
    this.selectedBudget.set(budget);
    this.vsActualLines.set([]);
    this.vsActualPeriodId.set(null);
    this.loadLines(budget.id);
    this.fiscalYearService.listPeriods(budget.fiscalYearId).subscribe((periods) => this.lineFiscalPeriods.set(periods));
  }

  protected readonly vsActualColumns = computed<DataTableColumn<BudgetVsActualLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'account', header: this.translate.instant('common.account'), alwaysVisible: true, cell: (row) => `${row.accountCode} -- ${row.accountName}` },
      { key: 'costCenter', header: this.translate.instant('budgets.costCenter'), cell: (row) => row.costCenterCode || '—' },
      { key: 'department', header: this.translate.instant('budgets.department'), cell: (row) => row.departmentCode || '—' },
      { key: 'branch', header: this.translate.instant('common.branch'), cell: (row) => row.branchCode || '—' },
      { key: 'project', header: this.translate.instant('budgets.project'), cell: (row) => row.projectCode || '—' },
      { key: 'budgeted', header: this.translate.instant('budgets.budgeted'), cell: (row) => row.budgetedAmount.toFixed(2) },
      { key: 'actual', header: this.translate.instant('budgets.actual'), cell: (row) => row.actualAmount.toFixed(2) },
      { key: 'variance', header: this.translate.instant('budgets.variance'), exportable: false },
      { key: 'variancePercent', header: this.translate.instant('budgets.variancePercent'), exportable: false },
    ];
  });

  protected onVsActualPeriodChange(fiscalPeriodId: string | null): void {
    this.vsActualPeriodId.set(fiscalPeriodId);

    const budget = this.selectedBudget();
    if (budget === null || fiscalPeriodId === null) {
      return;
    }

    this.budgetService.vsActual(budget.id, fiscalPeriodId).subscribe({
      next: (lines) => this.vsActualLines.set(lines),
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('budgets.vsActualLoadFailed')),
    });
  }

  protected createBudget(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (value.fiscalYearId === null) {
      return;
    }

    this.creating.set(true);

    this.budgetService.create({ code: value.code, name: value.name, fiscalYearId: value.fiscalYearId }, crypto.randomUUID()).subscribe({
      next: () => {
        this.createBudgetDialogOpen.set(false);
        this.toastService.success(this.translate.instant('budgets.created'));
        this.createForm.reset({ code: '', name: '', fiscalYearId: null });
        this.creating.set(false);
        this.loadBudgets();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('budgets.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected addLine(): void {
    const budget = this.selectedBudget();

    if (this.lineForm.invalid || budget === null) {
      return;
    }

    const value = this.lineForm.getRawValue();

    if (value.accountId === null || value.fiscalPeriodId === null || value.budgetedAmount === null) {
      return;
    }

    this.addingLine.set(true);

    this.budgetService
      .addLine(
        budget.id,
        {
          accountId: value.accountId,
          costCenterId: value.costCenterId,
          departmentId: value.departmentId,
          branchId: value.branchId,
          projectId: value.projectId,
          fiscalPeriodId: value.fiscalPeriodId,
          budgetedAmount: value.budgetedAmount,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.addLineDialogOpen.set(false);
          this.toastService.success(this.translate.instant('budgets.lineAdded'));
          this.lineForm.reset({ accountId: null, costCenterId: null, departmentId: null, branchId: null, projectId: null, fiscalPeriodId: null, budgetedAmount: null });
          this.addingLine.set(false);
          this.loadLines(budget.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('budgets.lineAddFailed'));
          this.addingLine.set(false);
        },
      });
  }

  private loadBudgets(): void {
    this.budgetService.list().subscribe((budgets) => this.budgets.set(budgets));
  }

  private loadLines(budgetId: string): void {
    this.budgetService.listLines(budgetId).subscribe((lines) => this.lines.set(lines));
  }
}
