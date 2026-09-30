import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    DatePickerModule,
    DecimalPipe,
    FormsModule,
    PharmacyNavComponent,
    RouterLink,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="reconciliation">
        <header class="reconciliation__header">
          <div>
            <h1>{{ 'reconciliation.title' | translate }}</h1>
            <p class="reconciliation__subtitle">{{ 'reconciliation.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        <div class="reconciliation__filters">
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
        </div>

        <p-table [value]="rows()" dataKey="dispenseLineId" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'review.dispenseNumber' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'reconciliation.patient' | translate }}</th>
              <th>{{ 'products.medication' | translate }}</th>
              <th>{{ 'locations.title' | translate }}</th>
              <th class="reconciliation__num">{{ 'reconciliation.dispensed' | translate }}</th>
              <th class="reconciliation__num">{{ 'reconciliation.issued' | translate }}</th>
              <th>{{ 'reconciliation.kind' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-row>
            <tr>
              <td>
                {{ row.dispenseNumber }}
                <div class="reconciliation__meta">{{ row.dispenseCreatedAt.slice(0, 10) }}</div>
              </td>
              <td>
                <p-tag [severity]="row.dispenseStatus === 'StockIssuePending' ? 'danger' : 'secondary'" [value]="'dispenseStatuses.' + row.dispenseStatus | translate" />
                @if (row.stockCommitError) {
                  <div class="reconciliation__meta">{{ row.stockCommitError }}</div>
                }
              </td>
              <td>{{ row.patientName }}</td>
              <td>
                {{ row.medicationGenericName }}
                <div class="reconciliation__meta">{{ row.productCode }} · {{ row.brandNameEn }}</div>
              </td>
              <td>{{ row.locationName }}</td>
              <td class="reconciliation__num">
                {{ row.dispensedQuantity | number: '1.0-4' }}
                @if (row.dispensedStockQuantity !== null) {
                  <div class="reconciliation__meta">= {{ row.dispensedStockQuantity | number: '1.0-4' }}</div>
                }
              </td>
              <td class="reconciliation__num">{{ row.issuedQuantity === null ? '—' : (row.issuedQuantity | number: '1.0-4') }}</td>
              <td><p-tag severity="warn" [value]="'reconciliation.kinds.' + row.kind | translate" /></td>
              <td>
                <p-button [text]="true" size="small" [label]="'queue.review' | translate" [routerLink]="['/queue', row.pharmacyOrderId ?? '']" [disabled]="!row.pharmacyOrderId" />
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="9" class="reconciliation__empty">{{ (ran() ? 'reconciliation.clean' : 'reconciliation.prompt') | translate }}</td>
            </tr>
          </ng-template>
        </p-table>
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

  protected readonly rows = signal<DispenseIssueDiscrepancy[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly from = signal<Date | null>(new Date(Date.now() - 7 * 24 * 60 * 60 * 1000));
  protected readonly to = signal<Date | null>(new Date());
  protected readonly locationId = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly ran = signal(false);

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
