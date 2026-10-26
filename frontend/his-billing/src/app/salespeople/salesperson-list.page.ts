import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TagModule } from 'primeng/tag';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { SalesTeam } from '../sales-teams/sales-team.models';
import { SalesTeamService } from '../sales-teams/sales-team.service';
import { SalesTerritory } from '../sales-territories/sales-territory.models';
import { SalesTerritoryService } from '../sales-territories/sales-territory.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { CommissionRule, Salesperson, SalespersonPerformance, SalesTarget, TargetAchievement } from './salesperson.models';
import { SalespersonService } from './salesperson.service';

@Component({
  selector: 'his-billing-salesperson-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [DecimalPipe],
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    DialogModule,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    DataTableCellDirective,
    DataTableComponent,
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

      <div class="sp-page">
        <p-dialog [header]="'salespeople.newSalesperson' | translate" [modal]="true" [(visible)]="createSalespersonDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form class="sp-page__form" (ngSubmit)="createSalesperson()">
            <pf-dynamic-form [definition]="createDefinition()" [form]="createForm" />
            <div class="sp-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="!createFormState.valid()" [label]="'salespeople.createSalesperson' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="salespeople()"
          [columns]="salespersonColumns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'salespeople.title' | translate"
          [description]="'salespeople.subtitle' | translate"
          [clickableRows]="true"
          [rowActions]="salespersonRowActions()"
          (rowClick)="onSelectSalesperson($event)"
        >
          <p-button toolbar-actions [label]="'salespeople.newSalesperson' | translate" icon="pi pi-plus" (onClick)="createSalespersonDialogOpen.set(true)" />
          <ng-template glCell="status" let-salesperson>
            <p-tag [severity]="salesperson.isActive ? 'success' : 'danger'" [value]="(salesperson.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>

        @if (selectedSalesperson() !== null) {
          <p-card [header]="'salespeople.performanceFor' | translate: { code: selectedSalesperson()!.code }">
            <div class="sp-page__row">
              <label class="sp-page__field">
                {{ 'salespeople.fiscalPeriod' | translate }} <span class="sp-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'salespeople.selectPeriod' | translate" [ngModel]="selectedFiscalPeriodId()" (ngModelChange)="onFiscalPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>

            @if (performance() !== null) {
              <div class="sp-page__performance">
                <div class="sp-page__stat">
                  <span class="sp-page__stat-label">{{ 'salespeople.invoices' | translate }}</span>
                  <span class="sp-page__stat-value">{{ performance()!.invoiceCount }}</span>
                </div>
                <div class="sp-page__stat">
                  <span class="sp-page__stat-label">{{ 'salespeople.revenue' | translate }}</span>
                  <span class="sp-page__stat-value">{{ performance()!.revenue | number: '1.2-2' }}</span>
                </div>
                <div class="sp-page__stat">
                  <span class="sp-page__stat-label">{{ 'salespeople.commissionWithPercent' | translate: { percent: performance()!.commissionPercentage } }}</span>
                  <span class="sp-page__stat-value">{{ performance()!.commission | number: '1.2-2' }}</span>
                </div>
              </div>
            }
          </p-card>

          <p-card [header]="'salespeople.salesTerritoryFor' | translate: { code: selectedSalesperson()!.code }">
            <div class="sp-page__row">
              <label class="sp-page__field">
                {{ 'salespeople.territory' | translate }}
                <p-select [options]="territoryOptions()" optionLabel="label" optionValue="id" [showClear]="true" [placeholder]="'salespeople.unassigned' | translate" [ngModel]="selectedSalesperson()!.salesTerritoryId" (ngModelChange)="assignTerritory($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>
          </p-card>

          <p-card [header]="'salespeople.salesTeamFor' | translate: { code: selectedSalesperson()!.code }">
            <div class="sp-page__row">
              <label class="sp-page__field">
                {{ 'salespeople.team' | translate }}
                <p-select [options]="teamOptions()" optionLabel="label" optionValue="id" [showClear]="true" [placeholder]="'salespeople.unassigned' | translate" [ngModel]="selectedSalesperson()!.salesTeamId" (ngModelChange)="assignTeam($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>
          </p-card>

          <div class="billing-actions-row">
            <p-button [label]="'salespeople.addCommissionRuleFor' | translate: { code: selectedSalesperson()!.code }" icon="pi pi-plus" (onClick)="createCommissionRuleDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'salespeople.addCommissionRuleFor' | translate: { code: selectedSalesperson()!.code }" [modal]="true" [(visible)]="createCommissionRuleDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="sp-page__subtitle">{{ 'salespeople.commissionRuleHint' | translate }}</p>
            <form class="sp-page__form" (ngSubmit)="createCommissionRule()">
              <pf-dynamic-form [definition]="commissionRuleDefinition()" [form]="commissionRuleForm" />
              <div class="sp-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="creatingCommissionRule()" [disabled]="!commissionRuleFormState.valid()" [label]="'salespeople.addRule' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <gl-data-table
            [items]="commissionRules()"
            [columns]="commissionRuleColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'salespeople.commissionRulesFor' | translate: { code: selectedSalesperson()!.code }"
          />

          <div class="billing-actions-row">
            <p-button [label]="'salespeople.setSalesTargetFor' | translate: { code: selectedSalesperson()!.code }" icon="pi pi-plus" (onClick)="createTargetDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'salespeople.setSalesTargetFor' | translate: { code: selectedSalesperson()!.code }" [modal]="true" [(visible)]="createTargetDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form class="sp-page__form" (ngSubmit)="createTarget()">
              <pf-dynamic-form [definition]="targetDefinition()" [form]="targetForm" />
              <div class="sp-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="creatingTarget()" [disabled]="!targetFormState.valid()" [label]="'salespeople.setTarget' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <gl-data-table
            [items]="targets()"
            [columns]="targetColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'salespeople.salesTargetsFor' | translate: { code: selectedSalesperson()!.code }"
          />

          @if (selectedFiscalPeriodId() !== null) {
            <p-card [header]="'salespeople.targetAchievementFor' | translate: { code: selectedSalesperson()!.code }">
              @if (targetAchievement() !== null) {
                <div class="sp-page__performance">
                  <div class="sp-page__stat">
                    <span class="sp-page__stat-label">{{ 'salespeople.target' | translate }}</span>
                    <span class="sp-page__stat-value">{{ targetAchievement()!.targetAmount | number: '1.2-2' }}</span>
                  </div>
                  <div class="sp-page__stat">
                    <span class="sp-page__stat-label">{{ 'salespeople.actualRevenue' | translate }}</span>
                    <span class="sp-page__stat-value">{{ targetAchievement()!.actualRevenue | number: '1.2-2' }}</span>
                  </div>
                  <div class="sp-page__stat">
                    <span class="sp-page__stat-label">{{ 'salespeople.variance' | translate }}</span>
                    <span class="sp-page__stat-value">{{ targetAchievement()!.variance | number: '1.2-2' }}</span>
                  </div>
                  <div class="sp-page__stat">
                    <span class="sp-page__stat-label">{{ 'salespeople.achievementPercent' | translate }}</span>
                    <span class="sp-page__stat-value">{{ targetAchievement()!.achievementPercentage | number: '1.2-2' }}%</span>
                  </div>
                </div>
              } @else {
                <p class="billing-empty__subtitle">{{ 'salespeople.noTargetForPeriod' | translate }}</p>
              }
            </p-card>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './salesperson-list.page.scss',
})
export class SalespersonListPage {
  private readonly salespersonService = inject(SalespersonService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly salesTerritoryService = inject(SalesTerritoryService);
  private readonly salesTeamService = inject(SalesTeamService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly createSalespersonDialogOpen = signal(false);
  protected readonly createCommissionRuleDialogOpen = signal(false);
  protected readonly createTargetDialogOpen = signal(false);
  protected readonly salespeople = signal<Salesperson[]>([]);
  protected readonly territories = signal<SalesTerritory[]>([]);
  protected readonly territoryOptions = computed(() => this.territories().map((t) => ({ id: t.id, label: `${t.code} -- ${t.name}` })));
  protected readonly teams = signal<SalesTeam[]>([]);
  protected readonly teamOptions = computed(() => this.teams().map((t) => ({ id: t.id, label: `${t.code} -- ${t.name}` })));
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedSalesperson = signal<Salesperson | null>(null);
  protected readonly selectedFiscalPeriodId = signal<string | null>(null);
  protected readonly performance = signal<SalespersonPerformance | null>(null);
  protected readonly targets = signal<SalesTarget[]>([]);
  protected readonly targetAchievement = signal<TargetAchievement | null>(null);
  protected readonly commissionRules = signal<CommissionRule[]>([]);
  protected readonly creating = signal(false);
  protected readonly creatingTarget = signal(false);
  protected readonly creatingCommissionRule = signal(false);

  protected readonly salespersonColumns = computed<DataTableColumn<Salesperson>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'email', header: this.translate.instant('salespeople.email'), cell: (row) => row.email || '—' },
      { key: 'commission', header: this.translate.instant('salespeople.commissionPercent'), cell: (row) => `${this.decimalPipe.transform(row.commissionPercentage, '1.0-2')}%` },
      { key: 'territory', header: this.translate.instant('salespeople.territory'), cell: (row) => row.salesTerritoryCode || '—' },
      { key: 'team', header: this.translate.instant('salespeople.team'), cell: (row) => row.salesTeamCode || '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly salespersonRowActions = computed<DataTableRowAction<Salesperson>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger',
        visible: (row) => row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
    ];
  });

  protected readonly commissionRuleColumns = computed<DataTableColumn<CommissionRule>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'minimumRevenue', header: this.translate.instant('salespeople.minimumRevenue'), alwaysVisible: true, cell: (row) => this.decimalPipe.transform(row.minimumRevenue, '1.2-2') ?? '' },
      { key: 'commission', header: this.translate.instant('salespeople.commissionPercent'), cell: (row) => `${this.decimalPipe.transform(row.commissionPercentage, '1.2-2')}%` },
    ];
  });

  protected readonly targetColumns = computed<DataTableColumn<SalesTarget>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'period', header: this.translate.instant('salespeople.period'), alwaysVisible: true, cell: (row) => row.fiscalPeriodName },
      { key: 'target', header: this.translate.instant('salespeople.target'), cell: (row) => this.decimalPipe.transform(row.targetAmount, '1.2-2') ?? '' },
    ];
  });

  protected readonly fiscalPeriodOptions = computed<readonly FieldOption[]>(() => this.fiscalPeriods().map((p) => ({ id: p.id, label: p.name })));

  private static readonly CREATE_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'email', fieldType: 'text' },
    { key: 'commissionPercentage', fieldType: 'number', required: true, validators: [Validators.min(0), Validators.max(100)] },
  ];

  private static readonly TARGET_FIELDS: readonly FieldDefinition[] = [
    { key: 'fiscalPeriodId', fieldType: 'select', required: true },
    { key: 'targetAmount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
  ];

  private static readonly COMMISSION_RULE_FIELDS: readonly FieldDefinition[] = [
    { key: 'minimumRevenue', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'commissionPercentage', fieldType: 'number', required: true, validators: [Validators.min(0), Validators.max(100)] },
  ];

  protected readonly createForm = buildFormGroup({ id: 'salesperson-create', fields: SalespersonListPage.CREATE_FIELDS });
  protected readonly targetForm = buildFormGroup({ id: 'salesperson-target', fields: SalespersonListPage.TARGET_FIELDS });
  protected readonly commissionRuleForm = buildFormGroup({ id: 'salesperson-commission-rule', fields: SalespersonListPage.COMMISSION_RULE_FIELDS });

  protected readonly createFormState = trackFormInstanceState(this.createForm);
  protected readonly targetFormState = trackFormInstanceState(this.targetForm);
  protected readonly commissionRuleFormState = trackFormInstanceState(this.commissionRuleForm);

  protected readonly createDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'salesperson-create',
      fields: [
        { ...SalespersonListPage.CREATE_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'SP1' } },
        { ...SalespersonListPage.CREATE_FIELDS[1], label: this.translate.instant('common.name') },
        { ...SalespersonListPage.CREATE_FIELDS[2], label: this.translate.instant('salespeople.email') },
        { ...SalespersonListPage.CREATE_FIELDS[3], label: this.translate.instant('salespeople.commissionPercent') },
      ],
    };
  });

  protected readonly targetDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'salesperson-target',
      fields: [
        { ...SalespersonListPage.TARGET_FIELDS[0], label: this.translate.instant('salespeople.fiscalPeriod'), props: { options: this.fiscalPeriodOptions(), placeholder: this.translate.instant('salespeople.selectPeriod') } },
        { ...SalespersonListPage.TARGET_FIELDS[1], label: this.translate.instant('salespeople.targetAmount') },
      ],
    };
  });

  protected readonly commissionRuleDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'salesperson-commission-rule',
      fields: [
        { ...SalespersonListPage.COMMISSION_RULE_FIELDS[0], label: this.translate.instant('salespeople.minimumRevenue') },
        { ...SalespersonListPage.COMMISSION_RULE_FIELDS[1], label: this.translate.instant('salespeople.commissionPercent') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.loadSalespeople();
    this.salesTerritoryService.list().subscribe((territories) => this.territories.set(territories));
    this.salesTeamService.list().subscribe((teams) => this.teams.set(teams));
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  protected onSelectSalesperson(salesperson: Salesperson): void {
    this.selectedSalesperson.set(salesperson);
    this.performance.set(null);
    this.targetAchievement.set(null);
    this.loadTargets(salesperson.id);
    this.loadCommissionRules(salesperson.id);

    const fiscalPeriodId = this.selectedFiscalPeriodId();
    if (fiscalPeriodId !== null) {
      this.loadPerformance(salesperson.id, fiscalPeriodId);
      this.loadTargetAchievement(salesperson.id, fiscalPeriodId);
    }
  }

  protected onFiscalPeriodChange(fiscalPeriodId: string | null): void {
    this.selectedFiscalPeriodId.set(fiscalPeriodId);
    this.performance.set(null);
    this.targetAchievement.set(null);

    const salesperson = this.selectedSalesperson();
    if (salesperson !== null && fiscalPeriodId !== null) {
      this.loadPerformance(salesperson.id, fiscalPeriodId);
      this.loadTargetAchievement(salesperson.id, fiscalPeriodId);
    }
  }

  protected toggleActive(salesperson: Salesperson): void {
    this.salespersonService.setActive(salesperson.id, false).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('salespeople.toast.deactivated'));
        this.loadSalespeople();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('salespeople.toast.updateFailed')),
    });
  }

  protected assignTerritory(salesTerritoryId: string | null): void {
    const salesperson = this.selectedSalesperson();

    if (salesperson === null) {
      return;
    }

    this.salespersonService.assignTerritory(salesperson.id, salesTerritoryId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(salesTerritoryId ? 'salespeople.toast.assignedToTerritory' : 'salespeople.toast.removedFromTerritory'));
        this.loadSalespeople();
        this.selectedSalesperson.update((current) => (current === null ? null : { ...current, salesTerritoryId }));
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('salespeople.toast.assignTerritoryFailed')),
    });
  }

  protected assignTeam(salesTeamId: string | null): void {
    const salesperson = this.selectedSalesperson();

    if (salesperson === null) {
      return;
    }

    this.salespersonService.assignTeam(salesperson.id, salesTeamId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(salesTeamId ? 'salespeople.toast.assignedToTeam' : 'salespeople.toast.removedFromTeam'));
        this.loadSalespeople();
        this.selectedSalesperson.update((current) => (current === null ? null : { ...current, salesTeamId }));
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('salespeople.toast.assignTeamFailed')),
    });
  }

  protected createSalesperson(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (value.commissionPercentage === null) {
      return;
    }

    this.creating.set(true);

    this.salespersonService
      .create({ code: value.code, name: value.name, email: value.email || null, commissionPercentage: value.commissionPercentage }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.createSalespersonDialogOpen.set(false);
          this.toastService.success(this.translate.instant('salespeople.toast.created'));
          this.createForm.reset({ code: '', name: '', email: '', commissionPercentage: null });
          this.creating.set(false);
          this.loadSalespeople();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('salespeople.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected createTarget(): void {
    const salesperson = this.selectedSalesperson();

    if (this.targetForm.invalid || salesperson === null) {
      return;
    }

    const value = this.targetForm.getRawValue();
    const fiscalPeriodId = value.fiscalPeriodId;
    const targetAmount = value.targetAmount;

    if (fiscalPeriodId === null || targetAmount === null) {
      return;
    }

    this.creatingTarget.set(true);

    this.salespersonService.createTarget(salesperson.id, { fiscalPeriodId, targetAmount }, crypto.randomUUID()).subscribe({
      next: () => {
        this.createTargetDialogOpen.set(false);
        this.toastService.success(this.translate.instant('salespeople.toast.targetSet'));
        this.targetForm.reset({ fiscalPeriodId: null, targetAmount: null });
        this.creatingTarget.set(false);
        this.loadTargets(salesperson.id);
        if (this.selectedFiscalPeriodId() === fiscalPeriodId) {
          this.loadTargetAchievement(salesperson.id, fiscalPeriodId);
        }
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('salespeople.toast.targetFailed'));
        this.creatingTarget.set(false);
      },
    });
  }

  protected createCommissionRule(): void {
    const salesperson = this.selectedSalesperson();

    if (this.commissionRuleForm.invalid || salesperson === null) {
      return;
    }

    const value = this.commissionRuleForm.getRawValue();
    const minimumRevenue = value.minimumRevenue;
    const commissionPercentage = value.commissionPercentage;

    if (minimumRevenue === null || commissionPercentage === null) {
      return;
    }

    this.creatingCommissionRule.set(true);

    this.salespersonService.createCommissionRule(salesperson.id, { minimumRevenue, commissionPercentage }, crypto.randomUUID()).subscribe({
      next: () => {
        this.createCommissionRuleDialogOpen.set(false);
        this.toastService.success(this.translate.instant('salespeople.toast.ruleAdded'));
        this.commissionRuleForm.reset({ minimumRevenue: null, commissionPercentage: null });
        this.creatingCommissionRule.set(false);
        this.loadCommissionRules(salesperson.id);
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('salespeople.toast.ruleFailed'));
        this.creatingCommissionRule.set(false);
      },
    });
  }

  private loadPerformance(salespersonId: string, fiscalPeriodId: string): void {
    this.salespersonService.getPerformance(salespersonId, fiscalPeriodId).subscribe({
      next: (performance) => this.performance.set(performance),
      error: () => this.toastService.error(this.translate.instant('salespeople.toast.performanceFailed')),
    });
  }

  private loadTargets(salespersonId: string): void {
    this.salespersonService.listTargets(salespersonId).subscribe((targets) => this.targets.set(targets));
  }

  private loadCommissionRules(salespersonId: string): void {
    this.salespersonService.listCommissionRules(salespersonId).subscribe((rules) => this.commissionRules.set(rules));
  }

  private loadTargetAchievement(salespersonId: string, fiscalPeriodId: string): void {
    this.salespersonService.getTargetAchievement(salespersonId, fiscalPeriodId).subscribe({
      next: (achievement) => this.targetAchievement.set(achievement),
      error: () => this.targetAchievement.set(null),
    });
  }

  private loadSalespeople(): void {
    this.salespersonService.list(true).subscribe((salespeople) => this.salespeople.set(salespeople));
  }
}
