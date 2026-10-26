import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { SalesTeam, TeamPerformance } from './sales-team.models';
import { SalesTeamService } from './sales-team.service';

@Component({
  selector: 'his-billing-sales-team-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    DialogModule,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="st-page">
        <p-dialog [header]="'salesTeams.new' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form class="st-page__form" (ngSubmit)="save()">
            <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
            <div class="st-page__form-actions">
              <p-button type="submit" [loading]="creating()" [disabled]="!formState.valid()" [label]="'salesTeams.add' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="teams()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [clickableRows]="true"
          [title]="'salesTeams.title' | translate"
          [description]="'salesTeams.subtitle' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="showInactive.set(false); loadTeams()"
          [rowActions]="rowActions()"
          (rowClick)="onSelectTeam($event)"
        >
          <p-button toolbar-actions [label]="'salesTeams.new' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
          <ng-template glFilters>
            <label class="st-page__toggle" for="st-show-inactive">
              <p-checkbox inputId="st-show-inactive" [ngModel]="showInactive()" (ngModelChange)="showInactive.set($event); loadTeams()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
              {{ 'common.showInactive' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="status" let-team>
            <p-tag [severity]="team.isActive ? 'success' : 'secondary'" [value]="(team.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>

        @if (selectedTeam() !== null) {
          <p-card [header]="'salesTeams.performanceFor' | translate: { code: selectedTeam()!.code }">
            <div class="st-page__row">
              <label class="st-page__field">
                {{ 'salesTeams.fiscalPeriod' | translate }} <span class="st-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'salesTeams.selectPeriod' | translate" [ngModel]="selectedFiscalPeriodId()" (ngModelChange)="onFiscalPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>

            @if (performance() !== null) {
              <div class="st-page__performance">
                <div class="st-page__stat">
                  <span class="st-page__stat-label">{{ 'salesTeams.salespeople' | translate }}</span>
                  <span class="st-page__stat-value">{{ performance()!.salespersonCount }}</span>
                </div>
                <div class="st-page__stat">
                  <span class="st-page__stat-label">{{ 'salesTeams.invoices' | translate }}</span>
                  <span class="st-page__stat-value">{{ performance()!.invoiceCount }}</span>
                </div>
                <div class="st-page__stat">
                  <span class="st-page__stat-label">{{ 'salesTeams.revenue' | translate }}</span>
                  <span class="st-page__stat-value">{{ performance()!.revenue | number: '1.2-2' }}</span>
                </div>
              </div>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './sales-team-list.page.scss',
})
export class SalesTeamListPage {
  private readonly salesTeamService = inject(SalesTeamService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly teams = signal<SalesTeam[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedTeam = signal<SalesTeam | null>(null);
  protected readonly selectedFiscalPeriodId = signal<string | null>(null);
  protected readonly performance = signal<TeamPerformance | null>(null);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'sales-team', fields: SalesTeamListPage.FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'sales-team',
      fields: [
        { ...SalesTeamListPage.FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'ALPHA' } },
        { ...SalesTeamListPage.FIELDS[1], label: this.translate.instant('common.name') },
      ],
    };
  });

  protected readonly activeFilterSummary = computed(() => (this.showInactive() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly columns = computed<DataTableColumn<SalesTeam>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-sync',
        label: this.translate.instant('common.activate'),
        visible: (row: SalesTeam) => !row.isActive,
        onClick: (row: SalesTeam) => this.toggleActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger' as const,
        visible: (row: SalesTeam) => row.isActive,
        onClick: (row: SalesTeam) => this.toggleActive(row),
      },
    ];
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.loadTeams();
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  protected onSelectTeam(team: SalesTeam | SalesTeam[] | undefined): void {
    if (!team || Array.isArray(team)) {
      return;
    }

    this.selectedTeam.set(team);
    this.performance.set(null);

    const fiscalPeriodId = this.selectedFiscalPeriodId();
    if (fiscalPeriodId !== null) {
      this.loadPerformance(team.id, fiscalPeriodId);
    }
  }

  protected onFiscalPeriodChange(fiscalPeriodId: string | null): void {
    this.selectedFiscalPeriodId.set(fiscalPeriodId);
    this.performance.set(null);

    const team = this.selectedTeam();
    if (team !== null && fiscalPeriodId !== null) {
      this.loadPerformance(team.id, fiscalPeriodId);
    }
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.salesTeamService.create(value, crypto.randomUUID()).subscribe({
      next: () => {
        this.saveDialogOpen.set(false);
        this.toastService.success(this.translate.instant('salesTeams.toast.created'));
        this.form.reset();
        this.creating.set(false);
        this.loadTeams();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('salesTeams.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected async toggleActive(team: SalesTeam): Promise<void> {
    const nextActive = !team.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('salesTeams.confirmDeactivate.title'),
        message: this.translate.instant('salesTeams.confirmDeactivate.message', { name: team.name }),
        confirmLabel: this.translate.instant('common.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.salesTeamService.setActive(team.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'salesTeams.toast.activated' : 'salesTeams.toast.deactivated'));
        this.loadTeams();
      },
      error: () => this.toastService.error(this.translate.instant('salesTeams.toast.statusFailed')),
    });
  }

  private loadPerformance(teamId: string, fiscalPeriodId: string): void {
    this.salesTeamService.getPerformance(teamId, fiscalPeriodId).subscribe({
      next: (performance) => this.performance.set(performance),
      error: () => this.toastService.error(this.translate.instant('salesTeams.toast.performanceFailed')),
    });
  }

  protected loadTeams(): void {
    this.salesTeamService.list(this.showInactive()).subscribe((teams) => this.teams.set(teams));
  }
}
