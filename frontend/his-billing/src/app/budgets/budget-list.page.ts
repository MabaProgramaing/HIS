import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ToastService, type AppError } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    DialogModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="bud-page">
        <header class="bud-page__header">
          <div>
            <h1>{{ 'budgets.title' | translate }}</h1>
            <p class="bud-page__subtitle">{{ 'budgets.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'budgets.newBudget' | translate" icon="pi pi-plus" (onClick)="createBudgetDialogOpen.set(true)" />
        </header>

        <p-dialog [header]="'budgets.newBudget' | translate" [modal]="true" [(visible)]="createBudgetDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form [formGroup]="createForm" (ngSubmit)="createBudget()" class="bud-page__form">
            <div class="bud-page__row">
              <label class="bud-page__field">
                {{ 'common.code' | translate }} <span class="bud-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="BUD-2026" />
              </label>
              <label class="bud-page__field">
                {{ 'common.name' | translate }} <span class="bud-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" [placeholder]="'budgets.namePlaceholder' | translate" />
              </label>
              <label class="bud-page__field">
                {{ 'budgets.fiscalYear' | translate }} <span class="bud-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalYearId" [options]="fiscalYears()" optionLabel="code" optionValue="id" [placeholder]="'budgets.selectYear' | translate" (onChange)="onCreateFormFiscalYearChange($event.value)" />
              </label>
            </div>
            <div class="bud-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="createForm.invalid" [label]="'budgets.createBudget' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-card [header]="'budgets.title' | translate">
          @if (budgets().length === 0) {
            <div class="bud-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-wallet" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'budgets.emptyTitle' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'budgets.emptySubtitle' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="budgets()" dataKey="id" styleClass="billing-table" selectionMode="single" [(selection)]="selectedBudget" (onRowSelect)="onSelectBudget($event.data)">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'budgets.fiscalYear' | translate }}</th>
                  <th>{{ 'budgets.version' | translate }}</th>
                  <th>{{ 'budgets.controlsSpending' | translate }}</th>
                  <th class="bud-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-budget>
                <tr [pSelectableRow]="budget">
                  <td class="bud-page__code">{{ budget.code }}</td>
                  <td>{{ budget.name }}</td>
                  <td>{{ budget.fiscalYearCode }}</td>
                  <td>
                    <p-tag [severity]="versionSeverity(budget)" [value]="('budgets.versionKind.' + budget.version) | translate" />
                    @if (budget.isSuperseded) {
                      <span class="bud-page__hint">{{ 'budgets.replacedByRevision' | translate }}</span>
                    }
                    @if (budget.sourceBudgetId) {
                      <span class="bud-page__hint">{{ 'budgets.fromSource' | translate: { code: sourceCode(budget) } }}</span>
                    }
                  </td>
                  <td>{{ (budget.isControlling ? 'common.yes' : 'common.no') | translate }}</td>
                  <td class="bud-page__actions-col">
                    <p-button
                      severity="secondary"
                      [text]="true"
                      [label]="'budgets.revise' | translate"
                      [disabled]="budget.version === 'Forecast' || budget.isSuperseded"
                      (onClick)="openVersion(budget, 'Revised', $event)"
                    />
                    <p-button
                      severity="secondary"
                      [text]="true"
                      [label]="'budgets.forecast' | translate"
                      [disabled]="budget.version === 'Forecast'"
                      (onClick)="openVersion(budget, 'Forecast', $event)"
                    />
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        @if (selectedBudget() !== null) {
          <div class="billing-actions-row">
            <p-button [label]="'budgets.addLineHeader' | translate: { code: selectedBudget()!.code }" icon="pi pi-plus" (onClick)="addLineDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'budgets.addLineHeader' | translate: { code: selectedBudget()!.code }" [modal]="true" [(visible)]="addLineDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="lineForm" (ngSubmit)="addLine()" class="bud-page__form">
              <div class="bud-page__row">
                <label class="bud-page__field">
                  {{ 'common.account' | translate }} <span class="bud-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="accountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" [placeholder]="'budgets.selectAccount' | translate">
                    <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                    <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                  </p-select>
                </label>
                <label class="bud-page__field">
                  {{ 'budgets.costCenter' | translate }}
                  <p-select formControlName="costCenterId" [options]="costCenters()" optionLabel="code" optionValue="id" [placeholder]="'budgets.none' | translate" [showClear]="true" />
                </label>
                <label class="bud-page__field">
                  {{ 'budgets.department' | translate }}
                  <p-select formControlName="departmentId" [options]="departments()" optionLabel="code" optionValue="id" [placeholder]="'budgets.none' | translate" [showClear]="true" />
                </label>
                <label class="bud-page__field">
                  {{ 'common.branch' | translate }}
                  <p-select formControlName="branchId" [options]="branches()" optionLabel="code" optionValue="id" [placeholder]="'budgets.none' | translate" [showClear]="true" />
                </label>
                <label class="bud-page__field">
                  {{ 'budgets.project' | translate }}
                  <p-select formControlName="projectId" [options]="projects()" optionLabel="code" optionValue="id" [placeholder]="'budgets.none' | translate" [showClear]="true" />
                </label>
                <label class="bud-page__field">
                  {{ 'budgets.fiscalPeriod' | translate }} <span class="bud-page__required" aria-hidden="true">*</span>
                  <p-select formControlName="fiscalPeriodId" [options]="lineFiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'budgets.selectPeriod' | translate" />
                </label>
                <label class="bud-page__field">
                  {{ 'budgets.budgetedAmount' | translate }} <span class="bud-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="budgetedAmount" />
                </label>
              </div>
              <div class="bud-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="addingLine()" [disabled]="lineForm.invalid" [label]="'budgets.addLine' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <p-card [header]="'budgets.linesHeader' | translate: { code: selectedBudget()!.code }">
            @if (!isEditable(selectedBudget()!)) {
              <p class="bud-page__hint bud-page__hint--block">{{ 'budgets.originalFixedHint' | translate }}</p>
            }
            @if (lines().length === 0) {
              <div class="bud-page__empty">
                <p class="billing-empty__subtitle">{{ 'budgets.noLines' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="lines()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'budgets.period' | translate }}</th>
                    <th>{{ 'common.account' | translate }}</th>
                    <th>{{ 'budgets.costCenter' | translate }}</th>
                    <th>{{ 'budgets.department' | translate }}</th>
                    <th>{{ 'common.branch' | translate }}</th>
                    <th>{{ 'budgets.project' | translate }}</th>
                    <th class="bud-page__amount-col">{{ 'budgets.budgeted' | translate }}</th>
                    @if (isEditable(selectedBudget()!)) {
                      <th class="bud-page__actions-col">{{ 'common.actions' | translate }}</th>
                    }
                  </tr>
                </ng-template>
                <ng-template #body let-line>
                  <tr>
                    <td>{{ line.fiscalPeriodName }}</td>
                    <td class="bud-page__code">{{ line.accountCode }}</td>
                    <td>{{ line.costCenterCode || '—' }}</td>
                    <td>{{ line.departmentCode || '—' }}</td>
                    <td>{{ line.branchCode || '—' }}</td>
                    <td>{{ line.projectCode || '—' }}</td>
                    <td class="bud-page__amount-col">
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
                    </td>
                    @if (isEditable(selectedBudget()!)) {
                      <td class="bud-page__actions-col">
                        @if (hasPendingEdit(line)) {
                          <p-button severity="secondary" [text]="true" [label]="'common.save' | translate" (onClick)="saveAmount(line)" />
                        }
                        <p-button severity="danger" [text]="true" [label]="'common.remove' | translate" (onClick)="removeLine(line)" />
                      </td>
                    }
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>

          <p-card [header]="'budgets.vsActualHeader' | translate: { code: selectedBudget()!.code }">
            <div class="bud-page__row">
              <label class="bud-page__field">
                {{ 'budgets.throughFiscalPeriod' | translate }} <span class="bud-page__required" aria-hidden="true">*</span>
                <p-select [options]="lineFiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'budgets.selectPeriod' | translate" [ngModel]="vsActualPeriodId()" (ngModelChange)="onVsActualPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>

            @if (vsActualLines().length === 0) {
              <div class="bud-page__empty">
                <p class="billing-empty__subtitle">{{ 'budgets.noVsActual' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="vsActualLines()" dataKey="accountId" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.account' | translate }}</th>
                    <th>{{ 'budgets.costCenter' | translate }}</th>
                    <th>{{ 'budgets.department' | translate }}</th>
                    <th>{{ 'common.branch' | translate }}</th>
                    <th>{{ 'budgets.project' | translate }}</th>
                    <th class="bud-page__amount-col">{{ 'budgets.budgeted' | translate }}</th>
                    <th class="bud-page__amount-col">{{ 'budgets.actual' | translate }}</th>
                    <th class="bud-page__amount-col">{{ 'budgets.variance' | translate }}</th>
                    <th class="bud-page__amount-col">{{ 'budgets.variancePercent' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-line>
                  <tr>
                    <td class="bud-page__code">{{ line.accountCode }} -- {{ line.accountName }}</td>
                    <td>{{ line.costCenterCode || '—' }}</td>
                    <td>{{ line.departmentCode || '—' }}</td>
                    <td>{{ line.branchCode || '—' }}</td>
                    <td>{{ line.projectCode || '—' }}</td>
                    <td class="bud-page__amount-col">{{ line.budgetedAmount | number: '1.2-2' }}</td>
                    <td class="bud-page__amount-col">{{ line.actualAmount | number: '1.2-2' }}</td>
                    <td class="bud-page__amount-col">
                      <span [class.bud-page__over]="line.varianceAmount < 0">{{ line.varianceAmount | number: '1.2-2' }}</span>
                    </td>
                    <td class="bud-page__amount-col">
                      @if (line.variancePercentage !== null) {
                        <span [class.bud-page__over]="line.variancePercentage < 0">{{ line.variancePercentage | number: '1.2-2' }}%</span>
                      } @else {
                        —
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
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
  private readonly formBuilder = inject(FormBuilder);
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

  protected readonly createForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    fiscalYearId: [null as string | null, Validators.required],
  });

  protected readonly lineForm = this.formBuilder.nonNullable.group({
    accountId: [null as string | null, Validators.required],
    costCenterId: [null as string | null],
    departmentId: [null as string | null],
    branchId: [null as string | null],
    projectId: [null as string | null],
    fiscalPeriodId: [null as string | null, Validators.required],
    budgetedAmount: [null as number | null, [Validators.required, Validators.min(0.01)]],
  });

  constructor() {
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

  protected openVersion(budget: Budget, kind: BudgetVersionKind, event: Event): void {
    event.stopPropagation();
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

  protected onSelectBudget(budget: Budget | Budget[] | undefined): void {
    if (!budget || Array.isArray(budget)) {
      return;
    }

    this.selectedBudget.set(budget);
    this.vsActualLines.set([]);
    this.vsActualPeriodId.set(null);
    this.loadLines(budget.id);
    this.fiscalYearService.listPeriods(budget.fiscalYearId).subscribe((periods) => this.lineFiscalPeriods.set(periods));
  }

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
