import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {LocalizedNamePipe} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { ClickableRowDirective } from '../shared/clickable-row.directive';
import { StockTransferStatus, StockTransferSummary, TRANSFER_STATUSES } from './distribution.models';
import { StockTransferService } from './distribution.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<StockTransferStatus, TagSeverity> = {
  Draft: 'secondary',
  Requested: 'info',
  PendingExternalApproval: 'warn',
  Approved: 'info',
  Picked: 'info',
  Dispatched: 'warn',
  InTransit: 'warn',
  Received: 'success',
  Closed: 'success',
  Rejected: 'danger',
  Cancelled: 'secondary',
};

@Component({
  selector: 'his-inventory-transfer-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ClickableRowDirective,
    FormsModule,
    InventoryPageComponent,
    InventoryListPageComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.stockTransfers' | translate"
      [subtitle]="'transfers58.subtitle' | translate"
    >

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="transfers().length"
        [totalCount]="totalCount()"
        [hasMore]="hasMore()"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        [exportRequest]="exportRequest()"
        (loadMore)="loadMore()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
            <p-iconfield class="transfer-list__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                [placeholder]="'transfers58.searchPlaceholder' | translate"
                [ngModel]="search()"
                (ngModelChange)="onSearchChange($event)"
              />
            </p-iconfield>

            <p-select
              [ngModel]="statusFilter()"
              (ngModelChange)="onStatusFilterChange($event)"
              [options]="statusOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
              [placeholder]="'transfers58.allStatuses' | translate"
            />

            <label class="inventory-checkbox" for="transfer-discrepancies">
              <p-checkbox
                inputId="transfer-discrepancies"
                [binary]="true"
                [ngModel]="discrepanciesOnly()"
                (ngModelChange)="onDiscrepanciesChange($event)"
              />
              {{ 'transfers58.discrepanciesOnly' | translate }}
            </label>
        </ng-container>

          <p-table [value]="transfers()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                <th>{{ 'transfers58.source' | translate }}</th>
                <th>{{ 'transfers58.destination' | translate }}</th>
                <th>{{ 'transfers58.dispatched' | translate }}</th>
                <th>{{ 'transfers58.variance' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th>{{ 'common.created' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr (click)="open(row)" hisInventoryClickableRow (rowActivate)="open(row)" class="transfer-list__row">
                <td>{{ row.number }}</td>
                <td>{{ row.sourceWarehouseName | localizedName: row.sourceWarehouseArabicName }}</td>
                <td>{{ row.destinationWarehouseName | localizedName: row.destinationWarehouseArabicName }}</td>
                <td>{{ row.totalDispatchedQuantity | number: '1.0-4' }}</td>
                <td>
                  @if (row.hasDiscrepancy) {
                    <p-tag severity="danger" [value]="row.totalVarianceQuantity" />
                  } @else {
                    —
                  }
                </td>
                <td>
                  <p-tag [severity]="severity(row.status)" [value]="'transfers58.statusValue.' + row.status | translate" />
                </td>
                <td>{{ row.createdAt | date: 'short' }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'transfers58.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'transfers58.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
      </his-inventory-list-page>

      </his-inventory-page>
  `,
  styleUrl: './transfer-list.page.scss',
})
export class TransferListPage {
  private readonly transferService = inject(StockTransferService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly transfers = signal<StockTransferSummary[]>([]);
  protected readonly search = signal('');
  protected readonly statusFilter = signal<StockTransferStatus | null>(null);
  protected readonly discrepanciesOnly = signal(false);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  /** How many rows match the filters in total, now that the API reports it. */
  protected readonly totalCount = signal<number | undefined>(undefined);

  /**
   * A failed load in place of the table, with a retry. As a toast it vanished and left an
   * empty table behind, which reads exactly like "there is nothing here".
   */
  protected readonly loadError = signal<string | null>(null);

  /** What is narrowing the list, so a short list is explicable without re-reading each control. */
  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];

    if (this.search()) {
      chips.push(`${this.translate.instant('common.search')}: ${this.search()}`);
    }

    const status = this.statusFilter();
    if (status) {
      chips.push(`${this.translate.instant('common.status')}: ${this.translate.instant('transfers58.statusValue.' + status)}`);
    }

    return chips;
  });


  protected readonly statusOptions = computed(() =>
    TRANSFER_STATUSES.map((value) => ({ value, label: this.translate.instant(`transfers58.statusValue.${value}`) })),
  );

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/stock-transfers',
    name: 'stock-transfers',
    params: { search: this.search() || undefined, status: this.statusFilter() ?? undefined, withDiscrepanciesOnly: this.discrepanciesOnly() || undefined },
  }));

  constructor() {
    this.load(true);
  }

  protected severity(status: StockTransferStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(true), 300);
  }

  protected onStatusFilterChange(status: StockTransferStatus | null): void {
    this.statusFilter.set(status);
    this.load(true);
  }

  protected onDiscrepanciesChange(value: boolean): void {
    this.discrepanciesOnly.set(value);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected open(row: StockTransferSummary): void {
    this.router.navigate(['/stock-transfers', row.id]);
  }

  protected clearFilters(): void {
    this.search.set('');
    this.statusFilter.set(null);
    this.load(true);
  }

  protected reload(): void {
    this.load(true);
  }

  private load(reset: boolean): void {
    this.loadError.set(null);
    if (reset) {
      this.nextCursor = null;
      this.transfers.set([]);
    }

    this.loading.set(true);

    this.transferService
      .list(this.search() || null, this.nextCursor, this.statusFilter(), this.discrepanciesOnly() || null)
      .subscribe({
        next: (page) => {
          this.transfers.update((current) => [...current, ...page.items]);
          this.nextCursor = page.nextCursor;
          this.hasMore.set(page.hasMore);
        this.totalCount.set(page.totalCount);
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set(this.translate.instant('transfers58.loadError'));
          this.loading.set(false);
        },
      });
  }
}
