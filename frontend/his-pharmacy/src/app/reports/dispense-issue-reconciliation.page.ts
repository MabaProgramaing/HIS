import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { DispenseIssueDiscrepancy } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';

/**
 * Dispensed versus issued (spec §8.1; HIS-075): every dispense line whose Inventory issue is
 * missing (the dispense is pending a retry, or the record is inconsistent), absent from the ledger,
 * or of a different quantity than the line's stock quantity. A report, not a fix: what to do about
 * a line is a person's decision -- "Retry issue" on the order for a pending one, an Inventory
 * adjustment or a correction elsewhere for a mismatch.
 */
@Component({
  selector: 'his-pharmacy-dispense-issue-reconciliation-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    DatePickerModule,
    DecimalPipe,
    FormsModule,
    PharmacyNavComponent,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="reconciliation">
        <gl-data-table
          [items]="rows()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'dispenseLineId'"
          [title]="'reconciliation.title' | translate"
          [description]="'reconciliation.subtitle' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="locationId.set(null); load()"
          [rowActions]="rowActions()"
        >
          <p-button toolbar-actions icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          <ng-template glFilters>
            <label class="reconciliation__field" for="reconciliation-from">
              {{ 'analytics.from' | translate }}
              <p-datepicker inputId="reconciliation-from" [ngModel]="from()" (ngModelChange)="from.set($event)" dateFormat="yy-mm-dd" appendTo="body" />
            </label>
            <label class="reconciliation__field" for="reconciliation-to">
              {{ 'analytics.to' | translate }}
              <p-datepicker inputId="reconciliation-to" [ngModel]="to()" (ngModelChange)="to.set($event)" dateFormat="yy-mm-dd" appendTo="body" />
            </label>
            <label class="reconciliation__field" for="reconciliation-location">
              {{ 'locations.title' | translate }}
              <p-select
                inputId="reconciliation-location"
                [ngModel]="locationId()"
                (ngModelChange)="locationId.set($event)"
                [options]="locations()"
                optionLabel="nameEn"
                optionValue="id"
                [showClear]="true"
                [placeholder]="'reconciliation.allLocations' | translate"
                appendTo="body"
              />
            </label>
            <p-button [label]="'analytics.apply' | translate" (onClick)="load()" />
          </ng-template>
          <ng-template glCell="dispenseNumber" let-row>
            {{ row.dispenseNumber }}
            <div class="reconciliation__meta">{{ row.dispenseCreatedAt.slice(0, 10) }}</div>
          </ng-template>
          <ng-template glCell="status" let-row>
            <p-tag [severity]="row.dispenseStatus === 'StockIssuePending' ? 'danger' : 'secondary'" [value]="'dispenseStatuses.' + row.dispenseStatus | translate" />
            @if (row.stockCommitError) {
              <div class="reconciliation__meta">{{ row.stockCommitError }}</div>
            }
          </ng-template>
          <ng-template glCell="medication" let-row>
            {{ row.medicationGenericName }}
            <div class="reconciliation__meta">{{ row.productCode }} · {{ row.brandNameEn }}</div>
          </ng-template>
          <ng-template glCell="dispensed" let-row>
            {{ row.dispensedQuantity | number: '1.0-4' }}
            @if (row.dispensedStockQuantity !== null) {
              <div class="reconciliation__meta">= {{ row.dispensedStockQuantity | number: '1.0-4' }}</div>
            }
          </ng-template>
          <ng-template glCell="kind" let-row>
            <p-tag severity="warn" [value]="'reconciliation.kinds.' + row.kind | translate" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './dispense-issue-reconciliation.page.scss',
})
export class DispenseIssueReconciliationPage {
  private readonly queueService = inject(QueueService);
  private readonly locationService = inject(LocationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);

  protected readonly rows = signal<DispenseIssueDiscrepancy[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly from = signal<Date | null>(new Date(Date.now() - 7 * 24 * 60 * 60 * 1000));
  protected readonly to = signal<Date | null>(new Date());
  protected readonly locationId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly ran = signal(false);

  protected readonly activeFilterSummary = computed(() => {
    const location = this.locations().find((l) => l.id === this.locationId());
    return location ? [location.nameEn] : [];
  });

  protected readonly columns = computed<DataTableColumn<DispenseIssueDiscrepancy>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'dispenseNumber', header: this.translate.instant('review.dispenseNumber'), alwaysVisible: true },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'patient', header: this.translate.instant('reconciliation.patient'), cell: (row) => row.patientName },
      { key: 'medication', header: this.translate.instant('products.medication'), exportable: false },
      { key: 'location', header: this.translate.instant('locations.title'), cell: (row) => row.locationName },
      { key: 'dispensed', header: this.translate.instant('reconciliation.dispensed'), exportable: false },
      {
        key: 'issued',
        header: this.translate.instant('reconciliation.issued'),
        cell: (row) => (row.issuedQuantity === null ? '—' : String(row.issuedQuantity)),
      },
      { key: 'kind', header: this.translate.instant('reconciliation.kind'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<DispenseIssueDiscrepancy>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-search',
        label: this.translate.instant('queue.review'),
        disabled: (row) => !row.pharmacyOrderId,
        onClick: (row) => void this.router.navigate(['/queue', row.pharmacyOrderId ?? '']),
      },
    ];
  });

  constructor() {
    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => this.locations.set(rows),
      error: () => this.locations.set([]),
    });
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.queueService
      .issueReconciliation({ from: toIsoDate(this.from()), to: toIsoDate(this.to()), pharmacyLocationId: this.locationId() })
      .subscribe({
        next: (rows) => {
          this.rows.set(rows);
          this.loading.set(false);
          this.ran.set(true);
        },
        error: () => {
          this.toastService.error(this.translate.instant('reconciliation.loadError'));
          this.loading.set(false);
        },
      });
  }
}

function toIsoDate(value: Date | null): string | null {
  if (!value) {
    return null;
  }
  const y = value.getFullYear();
  const m = String(value.getMonth() + 1).padStart(2, '0');
  const d = String(value.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}
