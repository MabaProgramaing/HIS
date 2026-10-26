import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  LocalizedNamePipe,
  PermissionService,
  PrintableDocumentComponent,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { GoodsReceipt, GoodsReceiptStatus, GoodsReceiptSummary } from '../purchase-orders/goods-receipt.models';
import { GoodsReceiptService } from '../purchase-orders/goods-receipt.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const GOODS_RECEIPT_STATUSES: readonly GoodsReceiptStatus[] = [
  'PendingInspection',
  'PartiallyInspected',
  'Inspected',
  'Posted',
  'Voided',
];

const STATUS_SEVERITY: Record<GoodsReceiptStatus, TagSeverity> = {
  Posted: 'info',
  Voided: 'danger',
  PendingInspection: 'warn',
  PartiallyInspected: 'warn',
  Inspected: 'success',
};

@Component({
  selector: 'his-inventory-goods-receipt-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    InventoryPageComponent,
    InventoryListPageComponent,
    DataTableCellDirective,
    DataTableComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    IconFieldModule,
    InputIconModule,
    CheckboxModule,
    InputTextModule,
    SelectModule,
    TagModule,
    PrintableDocumentComponent,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DatePipe is also injected directly for the table's `columns()` cell callback.
  providers: [DatePipe],
  template: `
    <his-inventory-page bare>
      <div class="goods-receipt-list no-print">
        <header class="goods-receipt-list__header">
          <div>
            <h1>{{ 'nav.goodsReceipts' | translate }}</h1>
            <p class="goods-receipt-list__subtitle">{{ 'goodsReceipts.list.subtitle' | translate }}</p>
          </div>
        </header>

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="receipts().length"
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
            <p-iconfield class="goods-receipt-list__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                [placeholder]="'goodsReceipts.list.searchPlaceholder' | translate"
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
              [placeholder]="'goodsReceipts.list.allStatuses' | translate"
            />

            <label class="inventory-checkbox" for="grn-open-discrepancies">
              <p-checkbox
                inputId="grn-open-discrepancies"
                [binary]="true"
                [ngModel]="openDiscrepanciesOnly()"
                (ngModelChange)="onOpenDiscrepanciesChange($event)"
              />
              {{ 'goodsReceipts.list.openDiscrepanciesOnly' | translate }}
            </label>
        </ng-container>

          <gl-data-table
            [items]="receipts()"
            [columns]="columns()"
            [loading]="loading()"
            [lazy]="false"
            [rowKey]="'id'"
            [clickableRows]="true"
            (rowClick)="open($event)"
            [rowActions]="rowActions()"
          >
            <ng-template glCell="supplierName" let-row>
              {{ row.supplierName | localizedName: row.supplierArabicName }}
            </ng-template>
            <ng-template glCell="warehouseName" let-row>
              {{ row.warehouseName | localizedName: row.warehouseArabicName }}
            </ng-template>
            <ng-template glCell="openDiscrepancyCount" let-row>
              @if (row.openDiscrepancyCount > 0) {
                <p-tag severity="warn" [value]="row.openDiscrepancyCount" />
              } @else {
                —
              }
            </ng-template>
            <ng-template glCell="status" let-row>
              <p-tag [severity]="severity(row.status)" [value]="'goodsReceipts.status.' + row.status | translate" />
            </ng-template>
          </gl-data-table>
      </his-inventory-list-page>

      </div>

      @if (printReceiptData(); as receipt) {
        <div class="print-only">
          <gl-printable-document [title]="printTitle(receipt)" [subtitle]="receipt.status">
            <dl class="goods-receipt-list__print-meta">
              <dt>{{ 'goodsReceipts.list.purchaseOrder' | translate }}</dt>
              <dd>{{ receipt.purchaseOrderNumber }}</dd>
              <dt>{{ 'common.supplier' | translate }}</dt>
              <dd>{{ receipt.supplierName | localizedName: receipt.supplierArabicName }}</dd>
              <dt>{{ 'common.warehouse' | translate }}</dt>
              <dd>{{ receipt.warehouseName | localizedName: receipt.warehouseArabicName }}</dd>
              <dt>{{ 'goodsReceipts.list.receivedAt' | translate }}</dt>
              <dd>{{ receipt.receivedAt | date: 'medium' }}</dd>
              <dt>{{ 'warehouseTransfers.detail.reference' | translate }}</dt>
              <dd>{{ receipt.referenceNumber || '—' }}</dd>
            </dl>

            <table class="goods-receipt-list__print-table">
              <thead>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'goodsReceipts.list.receivedQty' | translate }}</th>
                  <th>{{ 'goodsReceipts.list.bonus' | translate }}</th>
                  <th>{{ 'stockValuation.unitCost' | translate }}</th>
                  <th>{{ 'expiringStock.lotNumber' | translate }}</th>
                  <th>{{ 'expiringStock.expiryDate' | translate }}</th>
                </tr>
              </thead>
              <tbody>
                @for (line of receipt.lines; track line.id) {
                  <tr>
                    <td>{{ line.itemCode }}</td>
                    <td>{{ line.quantity }}</td>
                    <td>{{ line.bonusQuantity ?? '—' }}</td>
                    <td>{{ line.unitCost !== null ? (line.unitCost | number: '1.2-2') : '—' }}</td>
                    <td class="inventory-identifier">{{ line.lotNumber || '—' }}</td>
                    <td>{{ line.expiryDate || '—' }}</td>
                  </tr>
                }
              </tbody>
            </table>
            <p class="goods-receipt-list__print-note">
              {{ 'goodsReceipts.list.printNote' | translate }}
            </p>
          </gl-printable-document>
        </div>
      }
    </his-inventory-page>
  `,
  styleUrl: './goods-receipt-list.page.scss',
})
export class GoodsReceiptListPage {
  private readonly goodsReceiptService = inject(GoodsReceiptService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly receipts = signal<GoodsReceiptSummary[]>([]);
  protected readonly search = signal('');
  protected readonly statusFilter = signal<GoodsReceiptStatus | null>(null);
  protected readonly openDiscrepanciesOnly = signal(false);

  protected readonly statusOptions = computed(() =>
    GOODS_RECEIPT_STATUSES.map((value) => ({ value, label: this.translate.instant(`goodsReceipts.status.${value}`) })),
  );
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
      chips.push(`${this.translate.instant('common.status')}: ${this.translate.instant('goodsReceipts.status.' + status)}`);
    }

    return chips;
  });

  protected readonly voidingId = signal<string | null>(null);
  protected readonly printingId = signal<string | null>(null);
  protected readonly printReceiptData = signal<GoodsReceipt | null>(null);

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/goods-receipts',
    name: 'goods-receipts',
    params: { search: this.search() || undefined, status: this.statusFilter() ?? undefined, withOpenDiscrepanciesOnly: this.openDiscrepanciesOnly() || undefined },
  }));

  protected readonly columns = computed<DataTableColumn<GoodsReceiptSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('purchaseOrders.list.columnNumber'), alwaysVisible: true },
      { key: 'purchaseOrderNumber', header: this.translate.instant('goodsReceipts.list.purchaseOrder'), cell: (row) => row.purchaseOrderNumber },
      { key: 'supplierName', header: this.translate.instant('common.supplier') },
      { key: 'warehouseName', header: this.translate.instant('common.warehouse') },
      { key: 'referenceNumber', header: this.translate.instant('warehouseTransfers.detail.reference'), cell: (row) => row.referenceNumber || '—' },
      { key: 'deliveryNoteNumber', header: this.translate.instant('goodsReceipts.form.deliveryNoteNumber'), cell: (row) => row.deliveryNoteNumber || '—' },
      { key: 'receivedAt', header: this.translate.instant('goodsReceipts.list.received'), cell: (row) => this.datePipe.transform(row.receivedAt, 'short') ?? '' },
      { key: 'lineCount', header: this.translate.instant('goodsReceipts.list.batches'), cell: (row) => String(row.lineCount) },
      { key: 'openDiscrepancyCount', header: this.translate.instant('goodsReceipts.list.openDiscrepancies') },
      { key: 'status', header: this.translate.instant('common.status') },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<GoodsReceiptSummary>[]>(() => {
    this.translate.currentLang();

    const canWrite = this.permissionService.hasPermission('inventory:goods-receipts:write');

    return [
      {
        icon: 'pi pi-print',
        label: this.translate.instant('goodsReceipts.list.print'),
        loading: (row) => this.printingId() === row.id,
        onClick: (row) => this.printReceipt(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('warehouseTransfers.list.void'),
        severity: 'danger',
        visible: (row) => this.canVoid(row) && canWrite,
        loading: (row) => this.voidingId() === row.id,
        onClick: (row) => this.voidReceipt(row),
      },
    ];
  });

  constructor() {
    this.load(true);
  }

  protected onSearchChange(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(true), 300);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected open(receipt: GoodsReceiptSummary): void {
    this.router.navigate(['/goods-receipts', receipt.id]);
  }

  protected severity(status: GoodsReceiptStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  /**
   * An inspected receipt can be voided too: the backend checks that every unit the inspection
   * released is still on hand and refuses with the item and shortfall if not. That is a ledger
   * question, so the gate here is only "not already void".
   */
  protected canVoid(receipt: GoodsReceiptSummary): boolean {
    return receipt.status !== 'Voided';
  }

  protected onStatusFilterChange(status: GoodsReceiptStatus | null): void {
    this.statusFilter.set(status);
    this.load(true);
  }

  protected onOpenDiscrepanciesChange(value: boolean): void {
    this.openDiscrepanciesOnly.set(value);
    this.load(true);
  }

  protected printTitle(receipt: GoodsReceipt): string {
    return `${this.translate.instant('goodsReceipts.list.printTitlePrefix')} ${receipt.number}`;
  }

  protected printReceipt(receipt: GoodsReceiptSummary): void {
    this.printingId.set(receipt.id);

    this.goodsReceiptService.getById(receipt.id).subscribe({
      next: (fullReceipt) => {
        this.printReceiptData.set(fullReceipt);
        this.printingId.set(null);
        // Wait a tick for the print-only content to render before invoking the browser print dialog.
        setTimeout(() => window.print(), 0);
      },
      error: () => {
        this.toastService.error(this.translate.instant('goodsReceipts.list.printLoadError'));
        this.printingId.set(null);
      },
    });
  }

  protected async voidReceipt(receipt: GoodsReceiptSummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('goodsReceipts.list.voidConfirmTitle'),
      message: this.translate.instant(
        receipt.status === 'Inspected' || receipt.status === 'PartiallyInspected'
          ? 'goodsReceipts.list.voidInspectedConfirmMessage'
          : 'goodsReceipts.list.voidConfirmMessage',
      ),
      confirmLabel: this.translate.instant('goodsReceipts.list.voidConfirmLabel'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.voidingId.set(receipt.id);

    this.goodsReceiptService.void(receipt.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('goodsReceipts.list.voidedToast'));
        this.voidingId.set(null);
        this.load(true);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('goodsReceipts.list.voidError'));
        this.voidingId.set(null);
      },
    });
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
      this.receipts.set([]);
    }

    this.loading.set(true);

    this.goodsReceiptService
      .list(this.search() || null, this.nextCursor, {
        status: this.statusFilter(),
        withOpenDiscrepanciesOnly: this.openDiscrepanciesOnly() || null,
      })
      .subscribe({
        next: (page) => {
          this.receipts.update((current) => [...current, ...page.items]);
          this.nextCursor = page.nextCursor;
          this.hasMore.set(page.hasMore);
        this.totalCount.set(page.totalCount);
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set(this.translate.instant('goodsReceipts.list.loadError'));
          this.loading.set(false);
        },
      });
  }
}
