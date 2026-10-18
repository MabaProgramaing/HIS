import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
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

      <div class="st-page">
        <header class="st-page__header">
          <div>
            <h1>{{ 'salesTerritories.title' | translate }}</h1>
            <p class="st-page__subtitle">{{ 'salesTerritories.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'salesTerritories.new' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <div class="st-page__grid">
          <p-dialog [header]="'salesTerritories.new' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="st-page__form">
              <label class="st-page__field">
                {{ 'common.code' | translate }} <span class="st-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="EAST" />
              </label>
              <label class="st-page__field">
                {{ 'common.name' | translate }} <span class="st-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <div class="st-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" [label]="'salesTerritories.add' | translate" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="st-page__card-header">
                <span class="st-page__card-title">{{ 'salesTerritories.title' | translate }}</span>
                <label class="st-page__toggle" for="st-show-inactive">
                  <p-checkbox inputId="st-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>
            </ng-template>

            @if (territories().length === 0) {
              <div class="st-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-map" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'salesTerritories.emptyTitle' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'salesTerritories.emptyHint' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="territories()" dataKey="id" styleClass="billing-table" selectionMode="single" [(selection)]="selectedTerritory" (onRowSelect)="onSelectTerritory($event.data)">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="st-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-territory>
                  <tr [pSelectableRow]="territory">
                    <td class="st-page__code">{{ territory.code }}</td>
                    <td>{{ territory.name }}</td>
                    <td><p-tag [severity]="territory.isActive ? 'success' : 'secondary'" [value]="(territory.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="st-page__actions-col">
                      <p-button severity="secondary" [text]="true" [label]="(territory.isActive ? 'common.deactivate' : 'common.activate') | translate" (onClick)="toggleActive(territory)" />
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        </div>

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
  private readonly formBuilder = inject(FormBuilder);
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

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
  });

  constructor() {
    this.loadTerritories();
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.loadTerritories();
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

  private loadTerritories(): void {
    this.salesTerritoryService.list(this.showInactive()).subscribe((territories) => this.territories.set(territories));
  }
}
