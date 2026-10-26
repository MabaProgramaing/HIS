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
import { SalesTerritory, TerritoryPerformance } from './sales-territory.models';
import { SalesTerritoryService } from './sales-territory.service';

@Component({
  selector: 'his-billing-sales-territory-list-page',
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
        <p-dialog [header]="'salesTerritories.new' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form class="st-page__form" (ngSubmit)="save()">
            <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
            <div class="st-page__form-actions">
              <p-button type="submit" [loading]="creating()" [disabled]="!formState.valid()" [label]="'salesTerritories.add' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="territories()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [clickableRows]="true"
          [title]="'salesTerritories.title' | translate"
          [description]="'salesTerritories.subtitle' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="showInactive.set(false); loadTerritories()"
          [rowActions]="rowActions()"
          (rowClick)="onSelectTerritory($event)"
        >
          <p-button toolbar-actions [label]="'salesTerritories.new' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
          <ng-template glFilters>
            <label class="st-page__toggle" for="st-show-inactive">
              <p-checkbox inputId="st-show-inactive" [ngModel]="showInactive()" (ngModelChange)="showInactive.set($event); loadTerritories()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
              {{ 'common.showInactive' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="status" let-territory>
            <p-tag [severity]="territory.isActive ? 'success' : 'secondary'" [value]="(territory.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>

        @if (selectedTerritory() !== null) {
          <p-card [header]="'salesTerritories.performanceFor' | translate: { code: selectedTerritory()!.code }">
            <div class="st-page__row">
              <label class="st-page__field">
                {{ 'salesTerritories.fiscalPeriod' | translate }} <span class="st-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'salesTerritories.selectPeriod' | translate" [ngModel]="selectedFiscalPeriodId()" (ngModelChange)="onFiscalPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>

            @if (performance() !== null) {
              <div class="st-page__performance">
                <div class="st-page__stat">
                  <span class="st-page__stat-label">{{ 'salesTerritories.salespeople' | translate }}</span>
                  <span class="st-page__stat-value">{{ performance()!.salespersonCount }}</span>
                </div>
                <div class="st-page__stat">
                  <span class="st-page__stat-label">{{ 'salesTerritories.invoices' | translate }}</span>
                  <span class="st-page__stat-value">{{ performance()!.invoiceCount }}</span>
                </div>
                <div class="st-page__stat">
                  <span class="st-page__stat-label">{{ 'salesTerritories.revenue' | translate }}</span>
                  <span class="st-page__stat-value">{{ performance()!.revenue | number: '1.2-2' }}</span>
                </div>
              </div>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './sales-territory-list.page.scss',
})
export class SalesTerritoryListPage {
  private readonly salesTerritoryService = inject(SalesTerritoryService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly territories = signal<SalesTerritory[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedTerritory = signal<SalesTerritory | null>(null);
  protected readonly selectedFiscalPeriodId = signal<string | null>(null);
  protected readonly performance = signal<TerritoryPerformance | null>(null);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'sales-territory', fields: SalesTerritoryListPage.FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'sales-territory',
      fields: [
        { ...SalesTerritoryListPage.FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'EAST' } },
        { ...SalesTerritoryListPage.FIELDS[1], label: this.translate.instant('common.name') },
      ],
    };
  });

  protected readonly activeFilterSummary = computed(() => (this.showInactive() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly columns = computed<DataTableColumn<SalesTerritory>[]>(() => {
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
        visible: (row: SalesTerritory) => !row.isActive,
        onClick: (row: SalesTerritory) => this.toggleActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger' as const,
        visible: (row: SalesTerritory) => row.isActive,
        onClick: (row: SalesTerritory) => this.toggleActive(row),
      },
    ];
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.loadTerritories();
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  protected onSelectTerritory(territory: SalesTerritory | SalesTerritory[] | undefined): void {
    if (!territory || Array.isArray(territory)) {
      return;
    }

    this.selectedTerritory.set(territory);
    this.performance.set(null);

    const fiscalPeriodId = this.selectedFiscalPeriodId();
    if (fiscalPeriodId !== null) {
      this.loadPerformance(territory.id, fiscalPeriodId);
    }
  }

  protected onFiscalPeriodChange(fiscalPeriodId: string | null): void {
    this.selectedFiscalPeriodId.set(fiscalPeriodId);
    this.performance.set(null);

    const territory = this.selectedTerritory();
    if (territory !== null && fiscalPeriodId !== null) {
      this.loadPerformance(territory.id, fiscalPeriodId);
    }
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.salesTerritoryService.create(value, crypto.randomUUID()).subscribe({
      next: () => {
        this.saveDialogOpen.set(false);
        this.toastService.success(this.translate.instant('salesTerritories.toast.created'));
        this.form.reset();
        this.creating.set(false);
        this.loadTerritories();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('salesTerritories.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected async toggleActive(territory: SalesTerritory): Promise<void> {
    const nextActive = !territory.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('salesTerritories.confirmDeactivate.title'),
        message: this.translate.instant('salesTerritories.confirmDeactivate.message', { name: territory.name }),
        confirmLabel: this.translate.instant('common.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.salesTerritoryService.setActive(territory.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'salesTerritories.toast.activated' : 'salesTerritories.toast.deactivated'));
        this.loadTerritories();
      },
      error: () => this.toastService.error(this.translate.instant('salesTerritories.toast.statusFailed')),
    });
  }

  private loadPerformance(territoryId: string, fiscalPeriodId: string): void {
    this.salesTerritoryService.getPerformance(territoryId, fiscalPeriodId).subscribe({
      next: (performance) => this.performance.set(performance),
      error: () => this.toastService.error(this.translate.instant('salesTerritories.toast.performanceFailed')),
    });
  }

  protected loadTerritories(): void {
    this.salesTerritoryService.list(this.showInactive()).subscribe((territories) => this.territories.set(territories));
  }
}
