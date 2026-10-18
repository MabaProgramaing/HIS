import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    DialogModule,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="sp-page">
        <header class="sp-page__header">
          <div>
            <h1>Salespeople</h1>
            <p class="sp-page__subtitle">Attribute Sales Invoices to a salesperson from the Sales Invoices page, then look up revenue/commission here (spec §19). Revenue only counts invoices that have actually posted (Posted/PartiallyPaid/Paid) -- a Draft, Voided, or Cancelled invoice isn't revenue. Commission uses a salesperson's highest-qualifying Commission Rule tier for their revenue, if they have any, otherwise their own flat Commission %.</p>
          </div>
          <p-button label="New Salesperson" icon="pi pi-plus" (onClick)="createSalespersonDialogOpen.set(true)" />
        </header>

        <p-dialog header="New Salesperson" [modal]="true" [(visible)]="createSalespersonDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form [formGroup]="createForm" (ngSubmit)="createSalesperson()" class="sp-page__form">
            <div class="sp-page__row">
              <label class="sp-page__field">
                Code <span class="sp-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="SP1" />
              </label>
              <label class="sp-page__field">
                Name <span class="sp-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="sp-page__field">
                Email
                <input pInputText formControlName="email" />
              </label>
              <label class="sp-page__field">
                Commission % <span class="sp-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0" max="100" step="0.5" formControlName="commissionPercentage" />
              </label>
            </div>
            <div class="sp-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="createForm.invalid" label="Create Salesperson" />
            </div>
          </form>
        </p-dialog>

        <p-card header="Salespeople">
          @if (salespeople().length === 0) {
            <div class="sp-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-users" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No salespeople yet</p>
              <p class="billing-empty__subtitle">Create one using the button above.</p>
            </div>
          } @else {
            <p-table [value]="salespeople()" dataKey="id" styleClass="billing-table" selectionMode="single" [(selection)]="selectedSalesperson" (onRowSelect)="onSelectSalesperson($event.data)">
              <ng-template #header>
                <tr>
                  <th>Code</th>
                  <th>Name</th>
                  <th>Email</th>
                  <th>Commission %</th>
                  <th>Territory</th>
                  <th>Team</th>
                  <th>Status</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-salesperson>
                <tr [pSelectableRow]="salesperson">
                  <td class="sp-page__code">{{ salesperson.code }}</td>
                  <td>{{ salesperson.name }}</td>
                  <td>{{ salesperson.email || '—' }}</td>
                  <td>{{ salesperson.commissionPercentage | number: '1.0-2' }}%</td>
                  <td>{{ salesperson.salesTerritoryCode || '—' }}</td>
                  <td>{{ salesperson.salesTeamCode || '—' }}</td>
                  <td><p-tag [severity]="salesperson.isActive ? 'success' : 'danger'" [value]="salesperson.isActive ? 'Active' : 'Inactive'" /></td>
                  <td>
                    @if (salesperson.isActive) {
                      <p-button severity="secondary" [text]="true" label="Deactivate" (onClick)="toggleActive(salesperson)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        @if (selectedSalesperson() !== null) {
          <p-card [header]="'Performance -- ' + selectedSalesperson()!.code">
            <div class="sp-page__row">
              <label class="sp-page__field">
                Fiscal Period <span class="sp-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." [ngModel]="selectedFiscalPeriodId()" (ngModelChange)="onFiscalPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>

            @if (performance() !== null) {
              <div class="sp-page__performance">
                <div class="sp-page__stat">
                  <span class="sp-page__stat-label">Invoices</span>
                  <span class="sp-page__stat-value">{{ performance()!.invoiceCount }}</span>
                </div>
                <div class="sp-page__stat">
                  <span class="sp-page__stat-label">Revenue</span>
                  <span class="sp-page__stat-value">{{ performance()!.revenue | number: '1.2-2' }}</span>
                </div>
                <div class="sp-page__stat">
                  <span class="sp-page__stat-label">Commission ({{ performance()!.commissionPercentage }}%)</span>
                  <span class="sp-page__stat-value">{{ performance()!.commission | number: '1.2-2' }}</span>
                </div>
              </div>
            }
          </p-card>

          <p-card [header]="'Sales Territory -- ' + selectedSalesperson()!.code">
            <div class="sp-page__row">
              <label class="sp-page__field">
                Territory
                <p-select [options]="territoryOptions()" optionLabel="label" optionValue="id" [showClear]="true" placeholder="Unassigned" [ngModel]="selectedSalesperson()!.salesTerritoryId" (ngModelChange)="assignTerritory($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>
          </p-card>

          <p-card [header]="'Sales Team -- ' + selectedSalesperson()!.code">
            <div class="sp-page__row">
              <label class="sp-page__field">
                Team
                <p-select [options]="teamOptions()" optionLabel="label" optionValue="id" [showClear]="true" placeholder="Unassigned" [ngModel]="selectedSalesperson()!.salesTeamId" (ngModelChange)="assignTeam($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>
          </p-card>

          <div class="billing-actions-row">
            <p-button label="Add Commission Rule" icon="pi pi-plus" (onClick)="createCommissionRuleDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'Add Commission Rule -- ' + selectedSalesperson()!.code" [modal]="true" [(visible)]="createCommissionRuleDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="sp-page__subtitle">Revenue at or above the minimum uses this rate instead of the flat rate, once this is the highest-qualifying tier -- not a marginal/graduated blend.</p>
            <form [formGroup]="commissionRuleForm" (ngSubmit)="createCommissionRule()" class="sp-page__form">
              <div class="sp-page__row">
                <label class="sp-page__field">
                  Minimum Revenue <span class="sp-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0" step="0.01" formControlName="minimumRevenue" />
                </label>
                <label class="sp-page__field">
                  Commission % <span class="sp-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0" max="100" step="0.5" formControlName="commissionPercentage" />
                </label>
              </div>
              <div class="sp-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="creatingCommissionRule()" [disabled]="commissionRuleForm.invalid" label="Add Rule" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <p-card [header]="'Commission Rules -- ' + selectedSalesperson()!.code">
            @if (commissionRules().length === 0) {
              <div class="sp-page__empty">
                <p class="billing-empty__subtitle">No commission rules set -- the flat {{ selectedSalesperson()!.commissionPercentage }}% rate applies to all revenue.</p>
              </div>
            } @else {
              <p-table [value]="commissionRules()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Minimum Revenue</th>
                    <th class="sp-page__amount-col">Commission %</th>
                  </tr>
                </ng-template>
                <ng-template #body let-rule>
                  <tr>
                    <td class="sp-page__amount-col">{{ rule.minimumRevenue | number: '1.2-2' }}</td>
                    <td class="sp-page__amount-col">{{ rule.commissionPercentage | number: '1.2-2' }}%</td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>

          <div class="billing-actions-row">
            <p-button label="Set Sales Target" icon="pi pi-plus" (onClick)="createTargetDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'Set Sales Target -- ' + selectedSalesperson()!.code" [modal]="true" [(visible)]="createTargetDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="targetForm" (ngSubmit)="createTarget()" class="sp-page__form">
              <div class="sp-page__row">
                <label class="sp-page__field">
                  Fiscal Period <span class="sp-page__required" aria-hidden="true">*</span>
                  <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." formControlName="fiscalPeriodId" />
                </label>
                <label class="sp-page__field">
                  Target Amount <span class="sp-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.01" step="0.01" formControlName="targetAmount" />
                </label>
              </div>
              <div class="sp-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="creatingTarget()" [disabled]="targetForm.invalid" label="Set Target" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <p-card [header]="'Sales Targets -- ' + selectedSalesperson()!.code">
            @if (targets().length === 0) {
              <div class="sp-page__empty">
                <p class="billing-empty__subtitle">No targets set yet -- use the button above.</p>
              </div>
            } @else {
              <p-table [value]="targets()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Period</th>
                    <th class="sp-page__amount-col">Target</th>
                  </tr>
                </ng-template>
                <ng-template #body let-target>
                  <tr>
                    <td>{{ target.fiscalPeriodName }}</td>
                    <td class="sp-page__amount-col">{{ target.targetAmount | number: '1.2-2' }}</td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>

          @if (selectedFiscalPeriodId() !== null) {
            <p-card [header]="'Target Achievement -- ' + selectedSalesperson()!.code">
              @if (targetAchievement() !== null) {
                <div class="sp-page__performance">
                  <div class="sp-page__stat">
                    <span class="sp-page__stat-label">Target</span>
                    <span class="sp-page__stat-value">{{ targetAchievement()!.targetAmount | number: '1.2-2' }}</span>
                  </div>
                  <div class="sp-page__stat">
                    <span class="sp-page__stat-label">Actual Revenue</span>
                    <span class="sp-page__stat-value">{{ targetAchievement()!.actualRevenue | number: '1.2-2' }}</span>
                  </div>
                  <div class="sp-page__stat">
                    <span class="sp-page__stat-label">Variance</span>
                    <span class="sp-page__stat-value">{{ targetAchievement()!.variance | number: '1.2-2' }}</span>
                  </div>
                  <div class="sp-page__stat">
                    <span class="sp-page__stat-label">Achievement %</span>
                    <span class="sp-page__stat-value">{{ targetAchievement()!.achievementPercentage | number: '1.2-2' }}%</span>
                  </div>
                </div>
              } @else {
                <p class="billing-empty__subtitle">No target set for the selected period yet.</p>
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
  private readonly formBuilder = inject(FormBuilder);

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

  protected readonly createForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    email: [''],
    commissionPercentage: [null as number | null, [Validators.required, Validators.min(0), Validators.max(100)]],
  });

  protected readonly targetForm = this.formBuilder.nonNullable.group({
    fiscalPeriodId: [null as string | null, Validators.required],
    targetAmount: [null as number | null, [Validators.required, Validators.min(0.01)]],
  });

  protected readonly commissionRuleForm = this.formBuilder.nonNullable.group({
    minimumRevenue: [null as number | null, [Validators.required, Validators.min(0)]],
    commissionPercentage: [null as number | null, [Validators.required, Validators.min(0), Validators.max(100)]],
  });

  constructor() {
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

  protected onSelectSalesperson(salesperson: Salesperson | Salesperson[] | undefined): void {
    if (!salesperson || Array.isArray(salesperson)) {
      return;
    }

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
        this.toastService.success('Salesperson deactivated.');
        this.loadSalespeople();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to update salesperson.'),
    });
  }

  protected assignTerritory(salesTerritoryId: string | null): void {
    const salesperson = this.selectedSalesperson();

    if (salesperson === null) {
      return;
    }

    this.salespersonService.assignTerritory(salesperson.id, salesTerritoryId).subscribe({
      next: () => {
        this.toastService.success(salesTerritoryId ? 'Salesperson assigned to territory.' : 'Salesperson removed from territory.');
        this.loadSalespeople();
        this.selectedSalesperson.update((current) => (current === null ? null : { ...current, salesTerritoryId }));
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to assign territory.'),
    });
  }

  protected assignTeam(salesTeamId: string | null): void {
    const salesperson = this.selectedSalesperson();

    if (salesperson === null) {
      return;
    }

    this.salespersonService.assignTeam(salesperson.id, salesTeamId).subscribe({
      next: () => {
        this.toastService.success(salesTeamId ? 'Salesperson assigned to team.' : 'Salesperson removed from team.');
        this.loadSalespeople();
        this.selectedSalesperson.update((current) => (current === null ? null : { ...current, salesTeamId }));
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to assign team.'),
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
          this.toastService.success('Salesperson created.');
          this.createForm.reset({ code: '', name: '', email: '', commissionPercentage: null });
          this.creating.set(false);
          this.loadSalespeople();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to create salesperson.');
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
        this.toastService.success('Sales target set.');
        this.targetForm.reset({ fiscalPeriodId: null, targetAmount: null });
        this.creatingTarget.set(false);
        this.loadTargets(salesperson.id);
        if (this.selectedFiscalPeriodId() === fiscalPeriodId) {
          this.loadTargetAchievement(salesperson.id, fiscalPeriodId);
        }
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? 'Failed to set sales target.');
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
        this.toastService.success('Commission rule added.');
        this.commissionRuleForm.reset({ minimumRevenue: null, commissionPercentage: null });
        this.creatingCommissionRule.set(false);
        this.loadCommissionRules(salesperson.id);
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? 'Failed to add commission rule.');
        this.creatingCommissionRule.set(false);
      },
    });
  }

  private loadPerformance(salespersonId: string, fiscalPeriodId: string): void {
    this.salespersonService.getPerformance(salespersonId, fiscalPeriodId).subscribe({
      next: (performance) => this.performance.set(performance),
      error: () => this.toastService.error('Failed to load performance.'),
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
