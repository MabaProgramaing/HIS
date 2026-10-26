import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DataTableCellDirective, DataTableComponent, LocalizedNamePipe, PermissionService, type DataTableColumn } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { Subject, debounceTime } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { ListExportRequest } from '../shared/list-export.service';
import { PURCHASE_ORDER_STATUS_SEVERITY, PurchaseOrderStatus, PurchaseOrderSummary, TagSeverity } from './purchase-order.models';
import { PurchaseOrderService } from './purchase-order.service';

// The four statuses worth a tile: what is being drafted, what is waiting on someone, what is
// approved but not yet here, and what has landed. The rest of the lifecycle is reachable through
// the status filter without spending header room on it.
const KPI_STATUSES: readonly PurchaseOrderStatus[] = ['Draft', 'Submitted', 'Approved', 'Received'];

const STATUS_KEYS: { key: string; value: PurchaseOrderStatus | null }[] = [
  { key: 'purchaseOrders.list.statusAll', value: null },
  { key: 'purchaseOrders.list.statusDraft', value: 'Draft' },
  { key: 'purchaseOrders.list.statusSubmitted', value: 'Submitted' },
  { key: 'purchaseOrders.list.statusApproved', value: 'Approved' },
  { key: 'purchaseOrders.list.statusPartiallyReceived', value: 'PartiallyReceived' },
  { key: 'purchaseOrders.list.statusReceived', value: 'Received' },
  { key: 'purchaseOrders.list.statusCancelled', value: 'Cancelled' },
];

@Component({
  selector: 'his-inventory-purchase-order-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryListPageComponent,
    DataTableCellDirective,
    DataTableComponent,
    FormsModule,
    ButtonModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  // DatePipe is also injected directly for the table's `columns()` cell callback.
  providers: [DatePipe],
  template: `
    <his-inventory-page
      [title]="'purchaseOrders.list.title' | translate"
      [subtitle]="'purchaseOrders.list.subtitle' | translate"
    >
      @if (permissionService.hasPermission('inventory:purchase-orders:write')) {
        <p-button
          actions
          icon="pi pi-plus"
          [label]="'purchaseOrders.list.newButton' | translate"
          routerLink="/purchase-orders/new"
        />
      }

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="orders().length"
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
          <p-iconfield class="purchase-order-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'purchaseOrders.list.searchPlaceholder' | translate"
              [attr.aria-label]="'purchaseOrders.list.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
              [ngModelOptions]="{ standalone: true }"
            />
          </p-iconfield>

          <p-select
            [options]="statusOptions"
            optionLabel="label"
            optionValue="value"
            [ngModel]="status()"
            (ngModelChange)="onStatusChange($event)"
            [ngModelOptions]="{ standalone: true }"
            [ariaLabel]="'common.status' | translate"
            [placeholder]="'purchaseOrders.list.statusAll' | translate"
          />
        </ng-container>

        <!-- Each tile filters the list to exactly the rows it counts. A KPI you cannot act on is
             decoration, and these are counts of what is loaded rather than of what exists -- the
             API pages by cursor and returns no total -- so the only honest thing they can be is a
             shortcut into the list they are counting. -->
        <ng-container kpis>
          <div class="inventory-kpi-grid">
            @for (tile of kpiTiles(); track tile.status) {
              <button
                type="button"
                class="inventory-kpi-card inventory-kpi-card--link"
                [class.inventory-kpi-card--active]="status() === tile.status"
                (click)="onStatusChange(tile.status)"
              >
                <span class="inventory-kpi-card__label">
                  <span class="inventory-kpi-card__icon"><i [class]="'pi ' + tile.icon" aria-hidden="true"></i></span>
                  {{ tile.labelKey | translate }}
                </span>
                <!-- Blank until the count arrives. A zero that means "not asked yet" is the same
                     lie in a smaller font. -->
                <span class="inventory-kpi-card__value">{{ tile.count ?? '—' }}</span>
              </button>
            }
          </div>
        </ng-container>

        <gl-data-table
          [items]="orders()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [clickableRows]="true"
          (rowClick)="open($event)"
        >
          <ng-template glCell="supplierName" let-row>
            {{ row.supplierName | localizedName: row.supplierArabicName }}
          </ng-template>
          <ng-template glCell="warehouseName" let-row>
            {{ row.warehouseName | localizedName: row.warehouseArabicName }}
          </ng-template>
          <ng-template glCell="status" let-row>
            <p-tag [severity]="severity(row.status)" [value]="statusLabel(row.status)" />
          </ng-template>
        </gl-data-table>
      </his-inventory-list-page>
    </his-inventory-page>
  `,
  styleUrl: './purchase-order-list.page.scss',
})
export class PurchaseOrderListPage {
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly statusOptions = STATUS_KEYS.map((option) => ({
    label: this.translate.instant(option.key),
    value: option.value,
  }));

  private readonly statusLabelKeyByValue: Record<PurchaseOrderStatus, string> = {
    Draft: 'purchaseOrders.list.statusDraft',
    Submitted: 'purchaseOrders.list.statusSubmitted',
    PendingExternalApproval: 'purchaseOrders.list.statusPendingExternalApproval',
    Approved: 'purchaseOrders.list.statusApproved',
    Sent: 'purchaseOrders.list.statusSent',
    SupplierConfirmed: 'purchaseOrders.list.statusSupplierConfirmed',
    PartiallyReceived: 'purchaseOrders.list.statusPartiallyReceived',
    Received: 'purchaseOrders.list.statusReceived',
    FullyReceived: 'purchaseOrders.list.statusFullyReceived',
    Closed: 'purchaseOrders.list.statusClosed',
    Cancelled: 'purchaseOrders.list.statusCancelled',
  };

  protected statusLabel(status: PurchaseOrderStatus): string {
    return this.translate.instant(this.statusLabelKeyByValue[status]);
  }

  protected readonly orders = signal<PurchaseOrderSummary[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  /**
   * Set when a load fails, so the list says so in place of the table. As a toast it vanished and
   * left an empty table behind, which reads exactly like "there are no purchase orders".
   */
  protected readonly loadError = signal<string | null>(null);

  /** How many orders match the current filters in total, as reported by the API. */
  protected readonly totalCount = signal<number | undefined>(undefined);

  /**
   * The per-status totals behind the KPI tiles, each a real count from the API rather than a tally
   * of the rows on screen.
   *
   * One small request per status, fired once and refreshed after any action that moves an order
   * between them. They are cheap -- each asks for a single row and reads only the count off the
   * response -- and they are the difference between a tile that means something and a tile that
   * reports the page size.
   */
  protected readonly statusTotals = signal<Partial<Record<PurchaseOrderStatus, number>>>({});

  protected readonly search = signal('');
  protected readonly status = signal<PurchaseOrderStatus | null>(null);

  /**
   * One tile per status, each carrying a real total and filtering the list to the rows it counts.
   *
   * These used to be computed over `orders()` -- the twenty rows loaded, not the order book -- while
   * being labelled "Total orders". Now the API reports a filtered total, so the number means what
   * the label says. A tile shows nothing rather than a zero until its count has arrived: a
   * confident "0 awaiting approval" that turns out to be "not asked yet" is the same class of lie
   * this change removes.
   */
  protected readonly kpiTiles = computed(() => {
    const totals = this.statusTotals();

    const count = (status: PurchaseOrderStatus) => totals[status];

    return [
      { status: 'Draft' as const, labelKey: 'purchaseOrders.list.statusDraft', icon: 'pi-file-edit', count: count('Draft') },
      {
        status: 'Submitted' as const,
        labelKey: 'purchaseOrders.list.pendingApproval',
        icon: 'pi-clock',
        count: count('Submitted'),
      },
      {
        status: 'Approved' as const,
        labelKey: 'purchaseOrders.list.statusApproved',
        icon: 'pi-check',
        count: count('Approved'),
      },
      {
        status: 'Received' as const,
        labelKey: 'purchaseOrders.list.received',
        icon: 'pi-check-circle',
        count: count('Received'),
      },
    ];
  });

  /** What is narrowing the list right now, so a short list is explicable without re-reading every control. */
  protected readonly filterSummary = computed(() => {
    const chips: string[] = [];

    if (this.search()) {
      chips.push(`${this.translate.instant('common.search')}: ${this.search()}`);
    }

    const status = this.status();
    if (status) {
      chips.push(`${this.translate.instant('common.status')}: ${this.statusLabel(status)}`);
    }

    return chips;
  });

  protected clearFilters(): void {
    this.search.set('');
    this.status.set(null);
    this.load(true);
  }

  /**
   * Asks the API how many orders sit at each status, using the same filters as the list minus the
   * status itself. Each request returns a single row; only the total is read off it.
   */
  private loadStatusTotals(): void {
    for (const status of KPI_STATUSES) {
      this.purchaseOrderService
        .list(status, null, this.search() || null, null, null)
        .subscribe({
          next: (page) => {
            if (page.totalCount !== undefined) {
              this.statusTotals.update((current) => ({ ...current, [status]: page.totalCount }));
            }
          },
          // A tile that cannot be counted stays blank. The list itself has already reported any
          // real problem, and a second failure message for a decoration is noise.
          error: () => undefined,
        });
    }
  }

  protected reload(): void {
    this.load(true);
  }

  private readonly searchChanged = new Subject<string>();
  private nextCursor: string | null = null;

  /** The same list and filters the page loads, for the frame's Export CSV. */
  protected readonly exportRequest = computed<ListExportRequest>(() => ({
    path: '/inventory/purchase-orders',
    name: 'purchase-orders',
    params: { status: this.status() ?? undefined, search: this.search() || undefined },
  }));

  protected readonly columns = computed<DataTableColumn<PurchaseOrderSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('purchaseOrders.list.columnNumber'), alwaysVisible: true },
      { key: 'supplierName', header: this.translate.instant('common.supplier') },
      { key: 'warehouseName', header: this.translate.instant('common.warehouse') },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.statusLabel(row.status) },
      { key: 'createdAt', header: this.translate.instant('purchaseOrders.list.columnCreated'), cell: (row) => this.datePipe.transform(row.createdAt, 'short') ?? '' },
    ];
  });

  constructor() {
    // A dashboard tile (HIS-061) arrives with the filter it promised in the URL.
    const status = inject(ActivatedRoute).snapshot.queryParamMap.get('status') as PurchaseOrderStatus | null;
    if (status && status in PURCHASE_ORDER_STATUS_SEVERITY) {
      this.status.set(status);
    }
    this.load(true);

    this.searchChanged.pipe(debounceTime(300)).subscribe((search) => {
      this.search.set(search);
      this.load(true);
    });
  }

  protected severity(status: PurchaseOrderStatus): TagSeverity {
    return PURCHASE_ORDER_STATUS_SEVERITY[status];
  }

  protected onSearchChange(search: string): void {
    this.searchChanged.next(search);
  }

  protected onStatusChange(status: PurchaseOrderStatus | null): void {
    this.status.set(status);
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected open(order: PurchaseOrderSummary): void {
    this.router.navigate(['/purchase-orders', order.id]);
  }

  private load(reset: boolean): void {
    this.loadError.set(null);

    if (reset) {
      this.loadStatusTotals();
    }

    if (reset) {
      this.nextCursor = null;
      this.orders.set([]);
    }

    this.loading.set(true);

    this.purchaseOrderService.list(this.status(), this.nextCursor, this.search() || null).subscribe({
      next: (page) => {
        this.orders.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.totalCount.set(page.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('purchaseOrders.list.loadError'));
        this.loading.set(false);
      },
    });
  }
}
