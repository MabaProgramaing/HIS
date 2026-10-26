import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { DataTableCellDirective, DataTableComponent, LocalizedNamePipe, type DataTableColumn } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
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
    FormsModule,
    InventoryPageComponent,
    InventoryListPageComponent,
    DataTableCellDirective,
    DataTableComponent,
    ButtonModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DatePipe/DecimalPipe are also injected directly for the table's `columns()` cell callbacks.
  providers: [DatePipe, DecimalPipe],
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

          <gl-data-table
            [items]="transfers()"
            [columns]="columns()"
            [loading]="loading()"
            [lazy]="false"
            [rowKey]="'id'"
            [clickableRows]="true"
            (rowClick)="open($event)"
          >
            <ng-template glCell="sourceWarehouseName" let-row>
              {{ row.sourceWarehouseName | localizedName: row.sourceWarehouseArabicName }}
            </ng-template>
            <ng-template glCell="destinationWarehouseName" let-row>
              {{ row.destinationWarehouseName | localizedName: row.destinationWarehouseArabicName }}
            </ng-template>
            <ng-template glCell="variance" let-row>
              @if (row.hasDiscrepancy) {
                <p-tag severity="danger" [value]="row.totalVarianceQuantity" />
              } @else {
                —
              }
            </ng-template>
            <ng-template glCell="status" let-row>
              <p-tag [severity]="severity(row.status)" [value]="'transfers58.statusValue.' + row.status | translate" />
            </ng-template>
          </gl-data-table>
      </his-inventory-list-page>

      </his-inventory-page>
  `,
  styleUrl: './transfer-list.page.scss',
})
export class TransferListPage {
  private readonly transferService = inject(StockTransferService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);
  private readonly decimalPipe = inject(DecimalPipe);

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

  protected readonly columns = computed<DataTableColumn<StockTransferSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('purchaseOrders.list.columnNumber'), alwaysVisible: true },
      { key: 'sourceWarehouseName', header: this.translate.instant('transfers58.source') },
      { key: 'destinationWarehouseName', header: this.translate.instant('transfers58.destination') },
      {
        key: 'totalDispatchedQuantity',
        header: this.translate.instant('transfers58.dispatched'),
        cell: (row) => this.decimalPipe.transform(row.totalDispatchedQuantity, '1.0-4') ?? '',
      },
      { key: 'variance', header: this.translate.instant('transfers58.variance') },
      { key: 'status', header: this.translate.instant('common.status') },
      { key: 'createdAt', header: this.translate.instant('common.created'), cell: (row) => this.datePipe.transform(row.createdAt, 'short') ?? '' },
    ];
  });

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
