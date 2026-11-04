import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  AvailabilityPanelComponent,
  DataTableCellDirective,
  DataTableComponent,
  LocalizedNamePipe,
  PermissionService,
  StockCodePipe,
  SkeletonComponent,
  StatStripComponent,
  StatStripEntry,
  StatTileTone,
  TimelineComponent,
  TimelineEntry,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import {
  InventoryWorkspaceComponent,
  InventoryWorkspaceTabDirective,
  WorkspaceTab,
  parseWorkspaceTab,
} from '../shared/inventory-workspace.component';
import { TagModule } from 'primeng/tag';
import { WarehouseService } from '../warehouses/warehouse.service';
import { AdjustStockDrawerComponent } from '../shared/adjust-stock-drawer.component';
import { ItemOrderDialogComponent } from '../shared/item-order-dialog.component';
import { ItemLabelDialogComponent } from '../shared/item-label-dialog.component';
import { ItemRfqDialogComponent } from '../shared/item-rfq-dialog.component';
import { ItemTransferDialogComponent } from '../shared/item-transfer-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { ItemMovementAnalysisComponent } from '../item-movement-analysis/item-movement-analysis.component';
import { ItemIdentificationTabComponent } from './tabs/item-identification-tab.component';
import { ItemProfileTabComponent } from './tabs/item-profile-tab.component';
import { ItemPurchasingTabComponent } from './tabs/item-purchasing-tab.component';
import { Item360, Item360Balance, Item360Cover, Item360Document, Item360Lot, Item360Movement, StockCoverStatus } from './item.models';
import { ItemService } from './item.service';
import { PharmacyAvailabilityService, PharmacyItemAvailability } from './pharmacy-availability.service';

export type Item360Tab = 'profile' | 'identification' | 'stock' | 'purchasing' | 'history';

export const ITEM_360_TABS: readonly Item360Tab[] = [
  'profile',
  'identification',
  'stock',
  'purchasing',
  'history',
];

/**
 * What a tab used to be called, for links written before it grew.
 *
 * `movements` became `history` when the movement analysis joined the timeline on it, and
 * `suppliers` became `purchasing` when the reorder point, the pack size, the unit conversions and
 * the par levels joined the supplier list. Old `?tab=` links are out in bookmarks, in pasted
 * handover notes and in the two reports that deep-link here, and silently dropping them to the
 * default tab is the kind of breakage nobody reports.
 */
const ITEM_360_TAB_ALIASES: Readonly<Record<string, Item360Tab>> = {
  movements: 'history',
  suppliers: 'purchasing',
  overview: 'stock',
  lots: 'stock',
  documents: 'purchasing',
};

/** Resolves an alias to the tab it became, leaving anything else for `parseWorkspaceTab` to judge. */
export function resolveTabAlias(value: string | null): string | null {
  return value === null ? null : ITEM_360_TAB_ALIASES[value] ?? value;
}

/** Days of cover read against the supplier's lead time: the same judgement the replenishment page makes. */
export function coverTone(status: StockCoverStatus): StatTileTone {
  switch (status) {
    case 'Short':
      return 'danger';
    case 'Tight':
      return 'warning';
    case 'Covered':
      return 'success';
    default:
      return 'neutral';
  }
}

/** A lot's tone: blocked or expired is red, expiring within the window amber, otherwise calm. */
export function lotTone(lot: Item360Lot, expiringWithinDays: number): 'danger' | 'warn' | 'secondary' {
  if (lot.isRecallBlocked || (lot.daysUntilExpiry !== null && lot.daysUntilExpiry < 0)) {
    return 'danger';
  }
  return lot.daysUntilExpiry !== null && lot.daysUntilExpiry <= expiringWithinDays ? 'warn' : 'secondary';
}

/** The ledger's own labels where it has one; the enum name for the rest, so nothing renders as a raw key. */
const MOVEMENT_LABEL_KEY: Record<string, string> = {
  OpeningBalance: 'ledger.transactionTypes.openingBalance',
  Receipt: 'ledger.transactionTypes.inboundReceipt',
  Issue: 'ledger.transactionTypes.outboundIssue',
  PositiveAdjustment: 'ledger.transactionTypes.positiveAdjustment',
  NegativeAdjustment: 'ledger.transactionTypes.negativeAdjustment',
  TransferIn: 'ledger.transactionTypes.transferIn',
  TransferOut: 'ledger.transactionTypes.transferOut',
};

export function movementLabelKey(type: string): string {
  return MOVEMENT_LABEL_KEY[type] ?? type;
}

/** The tab from a `?tab=` value, defaulting to the stock view for anything unknown. */
export function parseTab(value: string | null): Item360Tab {
  return parseWorkspaceTab(resolveTabAlias(value), ITEM_360_TABS, 'stock');
}

/**
 * The five tabs as the workspace shell wants them. No per-tab permission yet: everything here is
 * covered by the `inventory:items:read` the route already guards. The Identification tab added
 * later carries `inventory:barcodes:read` / `inventory:rfid:read`, which is where the shell's
 * per-tab gating starts earning its keep.
 */
export const ITEM_360_WORKSPACE_TABS: readonly WorkspaceTab[] = ITEM_360_TABS.map((key) => ({
  key,
  labelKey: `item360.tabs.${key}`,
}));

/**
 * Item 360 (HIS-064): one page with everything about an item -- balances by warehouse and status,
 * lots with expiry, the movements timeline, suppliers and last prices, days of cover against par
 * levels, open documents and recalls -- read once from GetItem360Query. The sticky header carries
 * the key figures and the actions that pre-fill the forms behind them (order, adjust, transfer,
 * print a label); editing master data is a link to the form, not done here.
 */
@Component({
  selector: 'his-inventory-item-360-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    DatePipe,
    DecimalPipe,
    RouterLink,
    AvailabilityPanelComponent,
    InventoryPageComponent,
    LocalizedNamePipe,
    StockCodePipe,
    SkeletonComponent,
    AdjustStockDrawerComponent,
    ItemOrderDialogComponent,
    ItemLabelDialogComponent,
    ItemRfqDialogComponent,
    ItemTransferDialogComponent,
    StatStripComponent,
    TimelineComponent,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    InventoryWorkspaceComponent,
    InventoryWorkspaceTabDirective,
    ItemIdentificationTabComponent,
    ItemMovementAnalysisComponent,
    ItemProfileTabComponent,
    ItemPurchasingTabComponent,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page bare>
      <div class="item-360">
        @if (loading()) {
          <gl-skeleton height="6rem" />
          <gl-skeleton height="14rem" />
        } @else if (loadError()) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">{{ 'item360.loadError' | translate }}</p>
            <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="load()" />
          </div>
        } @else if (data(); as data) {
          <!-- Sticky: the identity, the figures and the actions stay while the tabs scroll. -->
          <his-inventory-workspace
            [tabs]="workspaceTabs"
            [activeTab]="tab()"
            (activeTabChange)="onTabChange($event)"
          >
            <header class="item-360__header" workspace-header>
            <div class="item-360__identity">
              <p class="item-360__breadcrumb">
                <a routerLink="/items">{{ 'nav.items' | translate }}</a>
                <span aria-hidden="true"> / </span>
                <span>{{ data.item.code }}</span>
              </p>
              <h1 class="item-360__title">
                {{ data.item.code }} — {{ data.item.name | localizedName: data.item.arabicName }}
                <p-tag
                  [severity]="data.item.isActive ? 'success' : 'secondary'"
                  [value]="data.item.isActive ? ('common.active' | translate) : ('common.inactive' | translate)"
                />
              </h1>
              <p class="item-360__meta">
                {{ data.item.categoryName | localizedName: data.item.categoryArabicName }} · {{ data.item.baseUomCode }}
                @if (data.item.gtin) {
                  · GTIN {{ data.item.gtin }}
                } @else if (data.item.barcode) {
                  · {{ data.item.barcode }}
                }
                @if (data.item.lotTrackingRequired) {
                  · {{ 'item360.lotTracked' | translate }}
                }
                @if (data.summary.lastMovementAt) {
                  · {{ 'item360.lastMovement' | translate }} {{ data.summary.lastMovementAt | date: 'short' }}
                }
              </p>
            </div>

            <div class="item-360__actions" role="group" [attr.aria-label]="'common.actions' | translate">
              @if (can('inventory:purchase-orders:write')) {
                <p-button size="small" icon="pi pi-shopping-cart" [label]="'item360.actions.order' | translate" (onClick)="openOrder()" />
              }
              @if (can('inventory:rfqs:write')) {
                <p-button size="small" severity="secondary" icon="pi pi-compass" [label]="'item360.actions.source' | translate" (onClick)="rfqOpen.set(true)" />
              }
              @if (can('inventory:ledger:write')) {
                <p-button size="small" severity="secondary" icon="pi pi-sliders-h" [label]="'item360.actions.adjust' | translate" (onClick)="openAdjust()" />
                <p-button size="small" severity="secondary" icon="pi pi-arrows-h" [label]="'item360.actions.transfer' | translate" (onClick)="openTransfer()" />
              }
              <p-button size="small" severity="secondary" icon="pi pi-print" [label]="'item360.actions.printLabel' | translate" (onClick)="labelOpen.set(true)" />
              @if (can('inventory:items:write')) {
                <p-button size="small" [text]="true" icon="pi pi-pencil" [label]="'item360.actions.edit' | translate" (onClick)="selectTab('profile')" />
              }
              <p-button size="small" [text]="true" icon="pi pi-refresh" [label]="'common.refresh' | translate" (onClick)="load()" />
            </div>

            <gl-stat-strip [entries]="facts()" [ariaLabel]="'item360.factsLabel' | translate" />
            </header>
              <!-- Profile: the item's own facts, editable a section at a time. -->
              <ng-template hisInventoryWorkspaceTab="profile">
                <his-inventory-item-profile-tab [itemRecord]="data.item" (saved)="load()" />
              </ng-template>

              <!-- Identification: what a scanner sees -- global identifiers, barcodes, RFID tags. -->
              <ng-template hisInventoryWorkspaceTab="identification">
                <his-inventory-item-identification-tab [itemRecord]="data.item" (saved)="load()" />
              </ng-template>

              <!-- Overview: balances by warehouse/location/status, and cover against par per warehouse. -->
              <!--
                Stock & batches: where the stock is, how long it covers, and which lots make it up.
                One tab because the second question is always asked of the first -- "1,240 on hand"
                is only actionable once you know three lots of it expire next month.
              -->
              <ng-template hisInventoryWorkspaceTab="stock">
                <div class="item-360__two-up">
                  <section class="item-360__panel" aria-labelledby="item-360-balances">
                    <h2 class="inventory-section-title" id="item-360-balances">{{ 'item360.balances.title' | translate }}</h2>
                    @if (data.balances.length) {
                      <gl-data-table [items]="balanceRows()" [columns]="balanceColumns()" [lazy]="false" [rowKey]="'key'">
                        <!--
                          The item is the page, so the code is composed from the subject rather
                          than from the row. This is the one screen that shows every place one
                          item is held at once, which makes it where someone looks up the code
                          to go and fetch it.
                        -->
                        <ng-template glCell="stockCode" let-row><span class="item-360__code">{{ row.warehouseCode | glStockCode: data.item.code }}</span></ng-template>
                        <ng-template glCell="warehouse" let-row>{{ row.warehouseCode }} <span class="item-360__muted">{{ row.warehouseName }}</span></ng-template>
                        <ng-template glCell="status" let-row><p-tag [severity]="row.stockStatus === 'Available' ? 'success' : 'warn'" [value]="'stockStatus.' + row.stockStatus | translate" /></ng-template>
                        <ng-template glCell="quantity" let-row>{{ row.quantityOnHand | number: '1.0-4' }}</ng-template>
                      </gl-data-table>
                    } @else {
                      <p class="item-360__muted">{{ 'item360.balances.empty' | translate }}</p>
                    }
                  </section>

                  <section class="item-360__panel" aria-labelledby="item-360-cover">
                    <h2 class="inventory-section-title" id="item-360-cover">{{ 'item360.cover.title' | translate }}</h2>
                    @if (data.cover.length) {
                      <ul class="item-360__cover">
                        @for (c of data.cover; track c.warehouseId) {
                          <li class="item-360__cover-row">
                            <span class="item-360__cover-warehouse">{{ c.warehouseCode }}</span>
                            <p-tag [severity]="coverSeverity(c)" [value]="coverLabel(c)" />
                            <span class="item-360__muted">
                              {{ 'item360.cover.rate' | translate }} {{ c.averageDailyConsumption | number: '1.0-2' }}/{{ 'item360.cover.day' | translate }}
                              @if (c.reorderPoint !== null) {
                                · {{ 'item360.cover.reorderPoint' | translate }} {{ c.reorderPoint | number: '1.0-2' }}
                              }
                              @if (c.parQuantity !== null) {
                                · {{ 'item360.cover.par' | translate }} {{ c.parQuantity | number: '1.0-2' }}
                              }
                              @if (c.supplierLeadTimeDays !== null) {
                                · {{ 'item360.cover.leadTime' | translate }} {{ c.supplierLeadTimeDays }} {{ 'item360.cover.days' | translate }}
                              }
                            </span>
                          </li>
                        }
                      </ul>
                      <a class="item-360__link" routerLink="/replenishment" [queryParams]="{ itemId: data.item.id }">{{ 'item360.cover.openReplenishment' | translate }}</a>
                    } @else {
                      <p class="item-360__muted">{{ 'item360.cover.empty' | translate }}</p>
                    }
                  </section>
                </div>

                @if (pharmacyAvailability(); as pharmacy) {
                  <section class="item-360__panel" aria-labelledby="item-360-pharmacy">
                    <h2 class="inventory-section-title" id="item-360-pharmacy">{{ 'item360.pharmacy.title' | translate }}</h2>
                    <p class="item-360__muted">{{ 'item360.pharmacy.hint' | translate }}</p>
                    @if (pharmacy.length === 0) {
                      <p class="item-360__muted">{{ 'item360.pharmacy.none' | translate }}</p>
                    }
                    <div class="item-360__pharmacy">
                      @for (location of pharmacy; track location.pharmacyLocationId) {
                        @for (product of location.products; track product.medicationProductId) {
                          <gl-availability-panel
                            [title]="location.locationNameEn + ' · ' + (product.brandNameEn | localizedName: product.brandNameAr)"
                            [quantities]="product.quantities"
                            [unit]="product.stockUnitName"
                            [dispensingUnit]="product.dispensingUnitName"
                            [lots]="pharmacyService.toLots(product)"
                            [alternatives]="pharmacyService.toAlternatives(product)"
                            [labels]="pharmacyLabels"
                          />
                        }
                      }
                    </div>
                  </section>
                }

                <section class="item-360__panel" aria-labelledby="item-360-lots">
                  <h2 class="inventory-section-title" id="item-360-lots">{{ 'item360.tabs.lots' | translate }}</h2>
                  @if (data.lots.length) {
                    <gl-data-table [items]="data.lots" [columns]="lotColumns()" [lazy]="false" [rowKey]="'lotId'" [rowClass]="lotRowClass">
                      <ng-template glCell="expiry" let-lot>
                        @if (lot.expiryDate) {
                          {{ lot.expiryDate | date: 'mediumDate' }}
                          <span class="item-360__muted">({{ lot.daysUntilExpiry }} {{ 'item360.cover.days' | translate }})</span>
                        } @else {
                          —
                        }
                      </ng-template>
                      <ng-template glCell="onHand" let-lot>{{ lot.quantityOnHand | number: '1.0-4' }}</ng-template>
                      <ng-template glCell="status" let-lot><p-tag [severity]="lotTone(lot)" [value]="lotLabel(lot) | translate" /></ng-template>
                    </gl-data-table>
                  } @else {
                    <p class="item-360__muted">{{ 'item360.lots.empty' | translate }}</p>
                  }
                </section>

                @if (data.recalls.length) {
                  <section class="item-360__panel item-360__panel--recall" aria-labelledby="item-360-recalls">
                    <h2 class="inventory-section-title" id="item-360-recalls">{{ 'item360.recalls.title' | translate }}</h2>
                    <ul class="item-360__list">
                      @for (r of data.recalls; track r.id) {
                        <li class="item-360__list-row">
                          <a class="item-360__link" [routerLink]="['/recalls', r.id]">{{ r.number }}</a>
                          <p-tag [severity]="r.status === 'Active' ? 'danger' : 'secondary'" [value]="'recalls.statusValue.' + r.status | translate" />
                          <span>{{ r.reason }}</span>
                          <span class="item-360__muted">{{ r.announcedAt | date: 'mediumDate' }} · {{ r.blockedLotCount }} {{ 'item360.recalls.blockedLots' | translate }}</span>
                        </li>
                      }
                    </ul>
                  </section>
                }
              </ng-template>

              <!--
                History: what happened recently, then the rate it happened at. The timeline is the
                last 50 movements from the /360 payload the page already holds; the analysis below it
                is a second read, so it only happens once this tab has been opened.
              -->
              <ng-template hisInventoryWorkspaceTab="history">
                <section class="item-360__panel" aria-labelledby="item-360-recent-movements">
                  <h2 class="inventory-section-title" id="item-360-recent-movements">
                    {{ 'item360.movements.recent' | translate }}
                  </h2>
                  @if (data.movements.length) {
                    <gl-timeline [entries]="movementEntries()" [ariaLabel]="'item360.movements.recent' | translate" />
                  } @else {
                    <p class="item-360__muted">{{ 'item360.movements.empty' | translate }}</p>
                  }
                </section>

                @if (can('inventory:reports:read')) {
                  <section class="item-360__panel" aria-labelledby="item-360-movement-analysis">
                    <h2 class="inventory-section-title" id="item-360-movement-analysis">
                      {{ 'item360.movements.analysis' | translate }}
                    </h2>
                    <his-inventory-item-movement-analysis [itemId]="data.item.id" />
                  </section>
                }
              </ng-template>

              <!--
                Purchasing: the item's own reorder point and pack size, the units it converts
                between, and who sells it. The supplier rows come from the /360 payload the page
                already holds; the conversions are the tab's own lazy read.
              -->
              <ng-template hisInventoryWorkspaceTab="purchasing">
                <his-inventory-item-purchasing-tab
                  [itemRecord]="data.item"
                  [suppliers]="data.suppliers"
                  [orderParams]="prefill()"
                  (saved)="load()"
                />

                <section class="item-360__panel" aria-labelledby="item-360-documents">
                  <h2 class="inventory-section-title" id="item-360-documents">
                    {{ 'item360.tabs.documents' | translate }}
                  </h2>
                  @if (data.openDocuments.length) {
                    <gl-data-table [items]="data.openDocuments" [columns]="documentColumns()" [lazy]="false" [rowKey]="'id'">
                      <ng-template glCell="kind" let-d>{{ 'item360.documents.kinds.' + d.kind | translate }}</ng-template>
                      <ng-template glCell="number" let-d><a class="item-360__link" [routerLink]="toAppRoute(d.route)">{{ d.number }}</a></ng-template>
                      <ng-template glCell="status" let-d><p-tag severity="info" [value]="d.status" /></ng-template>
                      <ng-template glCell="quantity" let-d>{{ d.quantity | number: '1.0-4' }}</ng-template>
                      <ng-template glCell="outstanding" let-d>{{ d.outstanding | number: '1.0-4' }}</ng-template>
                      <ng-template glCell="expected" let-d>{{ d.expectedDate ? (d.expectedDate | date: 'mediumDate') : '—' }}</ng-template>
                    </gl-data-table>
                  } @else {
                    <p class="item-360__muted">{{ 'item360.documents.empty' | translate }}</p>
                  }
                </section>
              </ng-template>
          </his-inventory-workspace>
        }
      </div>

      <!-- Every write this page offers happens here, over the page, with the item already chosen.
           Nothing in the action row navigates: leaving the record to act on it was the thing being
           complained about, and a form on another route also loses the tab, the scroll and the
           lot query param you arrived with. -->
      <his-inventory-adjust-stock-drawer
        [(visible)]="adjustOpen"
        [item]="adjustTarget()"
        [warehouses]="warehouseOptions()"
        (posted)="load()"
      />

      <his-inventory-item-order-dialog
        [(visible)]="orderOpen"
        [item]="orderTarget()"
        [suppliers]="supplierOptions()"
        [warehouses]="warehouseOptions()"
        [defaultWarehouseId]="defaultWarehouseId()"
        (ordered)="load()"
      />

      <his-inventory-item-transfer-dialog
        [(visible)]="transferOpen"
        [item]="adjustTarget()"
        [warehouses]="warehouseOptions()"
        [defaultWarehouseId]="defaultWarehouseId()"
        (transferred)="load()"
      />

      <his-inventory-item-label-dialog [(visible)]="labelOpen" [item]="labelTarget()" />

      <his-inventory-item-rfq-dialog
        [(visible)]="rfqOpen"
        [item]="rfqTarget()"
        [suppliers]="supplierOptions()"
        [uomCode]="data()?.item?.baseUomCode ?? null"
        (sent)="load()"
      />
    </his-inventory-page>
  `,
  styleUrl: './item-360.page.scss',
})
export class Item360Page {
  private readonly route = inject(ActivatedRoute);
  private readonly itemService = inject(ItemService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);
  private readonly warehouseService = inject(WarehouseService);
  protected readonly pharmacyService = inject(PharmacyAvailabilityService);
  protected readonly pharmacyLabels = this.pharmacyService.panelLabels();
  /** Null until the pharmacy answered (or the item is not a drug / the user may not see pharmacy stock). */
  protected readonly pharmacyAvailability = signal<PharmacyItemAvailability[] | null>(null);

  protected readonly workspaceTabs = ITEM_360_WORKSPACE_TABS;
  protected readonly expiringWithinDays = 90;

  protected readonly data = signal<Item360 | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  protected readonly tab = signal<Item360Tab>('stock');
  /** A `?lot=` in the URL (a search hit for a lot, HIS-063) opens the lots tab with that row marked. */
  protected readonly highlightLot = signal<string | null>(null);

  private readonly itemId = signal<string>('');

  /** The movements as timeline entries: in green, out amber, the ledger's own label for the type. */
  protected readonly movementEntries = computed<TimelineEntry[]>(() =>
    (this.data()?.movements ?? []).map((m) => this.toEntry(m)),
  );

  /** No single field on a balance row is unique (a warehouse can have several locations/statuses). */
  protected readonly balanceRows = computed(() =>
    (this.data()?.balances ?? []).map((row, index) => ({ ...row, key: `${row.warehouseId}-${row.locationId ?? 'none'}-${row.stockStatus}-${index}` })),
  );

  protected readonly balanceColumns = computed<DataTableColumn<Item360Balance & { key: string }>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'stockCode', header: this.translate.instant('stockOverview.columnStockCode'), alwaysVisible: true, exportable: false },
      { key: 'warehouse', header: this.translate.instant('item360.balances.warehouse'), exportable: false },
      { key: 'location', header: this.translate.instant('item360.balances.location'), cell: (row) => row.locationCode || '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'quantity', header: this.translate.instant('item360.balances.quantity'), exportable: false },
    ];
  });

  protected readonly lotColumns = computed<DataTableColumn<Item360Lot>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('item360.lots.number'), alwaysVisible: true, cell: (row) => row.lotNumber },
      { key: 'expiry', header: this.translate.instant('item360.lots.expiry'), exportable: false },
      { key: 'onHand', header: this.translate.instant('item360.lots.onHand'), exportable: false },
      { key: 'warehouses', header: this.translate.instant('item360.lots.warehouses'), cell: (row) => String(row.warehouseCount) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly lotRowClass = (lot: Item360Lot): string => (lot.lotNumber === this.highlightLot() ? 'item-360__row--highlight' : '');

  protected readonly documentColumns = computed<DataTableColumn<Item360Document>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'kind', header: this.translate.instant('item360.documents.kind'), alwaysVisible: true, exportable: false },
      { key: 'number', header: this.translate.instant('item360.documents.number'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'warehouse', header: this.translate.instant('item360.balances.warehouse'), cell: (row) => row.warehouseCode },
      { key: 'quantity', header: this.translate.instant('item360.documents.quantity'), exportable: false },
      { key: 'outstanding', header: this.translate.instant('item360.documents.outstanding'), exportable: false },
      { key: 'expected', header: this.translate.instant('item360.documents.expected'), exportable: false },
    ];
  });

  /**
   * The figures across the top of the page, as a strip rather than the six tiles that used to be
   * here.
   *
   * <p>
   * Six bordered tiles, each ~94px tall with a 30px figure in it, and on a real item five of them
   * read <b>0</b>: nothing available, nothing quarantined, nothing expiring, no recalls. Half a
   * screenful of furniture spent saying that nothing is wrong, above the record somebody opened the
   * page to read. `gl-stat-strip` drops a zero unless the entry asks to stay.
   * </p>
   *
   * <p>
   * On hand asks to stay, because zero stock is itself the news -- the one figure here whose
   * absence is the headline rather than the all-clear. The warehouse count moves into its label
   * instead of a tile hint: the hint sat on one tile out of six and, because they shared a stretched
   * grid row, made all six about 27px taller to accommodate it.
   * </p>
   *
   * <p>
   * The two figures that used to switch tabs with a bare `(click)` are real links now, to this page
   * with a `?tab=`. The workspace shell already owns that parameter, so the link is the same
   * navigation the tab strip performs -- and it is reachable by keyboard and shows a target on
   * hover, neither of which a `(click)` on a tile ever did.
   * </p>
   */
  protected readonly facts = computed<StatStripEntry[]>(() => {
    const data = this.data();
    if (!data) {
      return [];
    }

    const summary = data.summary;
    const t = (key: string, params?: Record<string, unknown>) => this.translate.instant(key, params);
    const here = ['/items', data.item.id];

    // Annotated rather than inferred: left to itself TypeScript unions the six literals and gives
    // the ones with only a `tab` query param a `status?: undefined`, which then fails the
    // Record<string, string> index signature.
    const entries: StatStripEntry[] = [
      {
        label: t('item360.tiles.onHand', { count: summary.warehouseCount }),
        value: summary.totalOnHand,
        tone: 'primary',
        always: true,
      },
      { label: t('item360.tiles.available'), value: summary.availableOnHand, tone: 'success' },
      { label: t('item360.tiles.quarantined'), value: summary.quarantinedOnHand, tone: 'warning' },
      {
        label: t('item360.tiles.expiringLots', { days: this.expiringWithinDays }),
        value: summary.expiringSoonLotCount,
        tone: 'warning',
        route: here,
        queryParams: { tab: 'stock' },
      },
      {
        label: t('item360.tiles.openDocuments'),
        value: summary.openDocumentCount,
        tone: 'primary',
        route: here,
        queryParams: { tab: 'purchasing' },
      },
      {
        label: t('item360.tiles.openRecalls'),
        value: summary.openRecallCount,
        tone: 'danger',
        route: '/recalls',
        queryParams: { status: 'Active' },
      },
    ];

    return entries;
  });

  /** The query params every "act on this item" button carries: the item, and the first warehouse it has stock in. */
  protected readonly prefill = computed<Record<string, string>>(() => {
    const data = this.data();
    const warehouseId = data?.balances.find((b) => b.stockStatus === 'Available')?.warehouseId ?? data?.balances[0]?.warehouseId;
    return { ...(data ? { itemId: data.item.id } : {}), ...(warehouseId ? { warehouseId } : {}) };
  });

  protected prefillFor(supplierId: string): Record<string, string> {
    return { ...this.prefill(), supplierId };
  }

  // ---- Adjust stock -----------------------------------------------------------------------------
  //
  // The drawer already exists and two list pages already host it, so this page becomes its third
  // host and writes no new form. Worth noting what that fixes beyond the navigation: the button
  // used to open `/adjustments/new`, which needs `inventory:adjustments:write` and produces a
  // *Draft* that still has to be proposed, authorised and posted -- while the button is gated on
  // `inventory:ledger:write`. So the permission promised a stock correction and the destination
  // delivered the first step of a three-signature document. The drawer posts the correction the
  // permission describes.

  protected readonly adjustOpen = signal(false);

  protected readonly warehouseOptions = signal<{ label: string; value: string }[]>([]);

  /** The drawer's subject is always this page's item; it only needs the shape the drawer reads. */
  protected readonly adjustTarget = computed(() => {
    const item = this.data()?.item;
    return item ? { id: item.id, code: item.code, name: item.name } : null;
  });

  protected openAdjust(): void {
    this.loadWarehousesOnce();
    this.adjustOpen.set(true);
  }

  /**
   * The warehouses the write dialogs choose from. Fetched once on first open rather than with the
   * page, because most visits here are to read and the list is only needed by someone who presses
   * an action. `balances` on the 360 payload is not a substitute: it holds only the warehouses this
   * item already has stock in, which is wrong for a positive adjustment and wrong for a transfer
   * destination -- the two cases where the warehouse you want is the one with none of it.
   */
  private loadWarehousesOnce(): void {
    if (this.warehouseOptions().length > 0) {
      return;
    }
    this.warehouseService.list().subscribe((warehouses) =>
      this.warehouseOptions.set(
        warehouses.map((w) => ({ label: `${w.code} — ${this.localizedName(w.name, w.arabicName)}`, value: w.id })),
      ),
    );
  }

  // ---- Order and transfer ------------------------------------------------------------------------

  protected readonly orderOpen = signal(false);
  protected readonly transferOpen = signal(false);
  protected readonly labelOpen = signal(false);
  protected readonly rfqOpen = signal(false);

  /** The order dialog needs the carton size as well, to decide whether to offer ordering in cartons. */
  protected readonly orderTarget = computed(() => {
    const item = this.data()?.item;
    return item
      ? { id: item.id, code: item.code, name: item.name, unitsPerCarton: item.unitsPerCarton ?? null }
      : null;
  });

  /**
   * The suppliers already on the 360 payload, preferred ones first -- so ordering needs no extra
   * read at all. Someone wanting a supplier this item has never been bought from still has the full
   * purchase-order form, which is the right place for an unusual order.
   */
  protected readonly supplierOptions = computed(() =>
    [...(this.data()?.suppliers ?? [])]
      .sort((a, b) => Number(b.isPreferred) - Number(a.isPreferred))
      .map((s) => ({
        label: s.isPreferred
          ? `${s.supplierCode} — ${s.supplierName} (${this.translate.instant('item360.order.preferred')})`
          : `${s.supplierCode} — ${s.supplierName}`,
        value: s.supplierId,
      })),
  );

  /** The label dialog needs the Arabic name too, since a label prints in the reader's language. */
  protected readonly labelTarget = computed(() => {
    const item = this.data()?.item;
    return item ? { id: item.id, code: item.code, name: item.name, arabicName: item.arabicName ?? null } : null;
  });

  /** The RFQ line needs a unit of measure, and the server requires one; the item's base unit is it. */
  protected readonly rfqTarget = computed(() => {
    const item = this.data()?.item;
    return item ? { id: item.id, code: item.code, name: item.name, baseUomId: item.baseUomId } : null;
  });

  /** Where the item already has available stock: the sensible starting warehouse for either write. */
  protected readonly defaultWarehouseId = computed<string | null>(() => this.prefill()['warehouseId'] ?? null);

  protected openOrder(): void {
    this.loadWarehousesOnce();
    this.orderOpen.set(true);
  }

  protected openTransfer(): void {
    this.loadWarehousesOnce();
    this.transferOpen.set(true);
  }

  private localizedName(name: string, arabicName: string | null): string {
    return this.translate.currentLang() === 'ar' && arabicName ? arabicName : name;
  }

  constructor() {
    this.route.paramMap.subscribe((params) => {
      this.itemId.set(params.get('id') ?? '');
      const lot = this.route.snapshot.queryParamMap.get('lot');
      this.highlightLot.set(lot);
      // Which tab a bare URL opens is the route's business: `/items/:id` is where someone goes to
      // work on the item, `/items/:id/360` is where they go to look at its stock. `?tab=` still
      // wins over both, and a `?lot=` beats everything.
      const fallback = parseTab((this.route.snapshot.data?.['defaultTab'] as string | undefined) ?? null);
      this.tab.set(
        lot
          ? 'stock'
          : parseWorkspaceTab(resolveTabAlias(this.route.snapshot.queryParamMap.get('tab')), ITEM_360_TABS, fallback),
      );
      this.load();
    });
  }

  protected can(permission: string): boolean {
    return this.permissionService.hasPermission(permission);
  }

  /**
   * Switches tab. The URL is not written here any more: the workspace shell owns `?tab=`, so that
   * a tile, a cross-link and the tab strip itself cannot each decide differently -- and so the tab
   * the page read out of the URL on load is not written straight back.
   */
  protected selectTab(tab: Item360Tab): void {
    this.tab.set(tab);
  }

  protected onTabChange(value: string | number | undefined): void {
    this.selectTab(parseTab(String(value ?? 'stock')));
  }

  protected coverSeverity(cover: Item360Cover): 'danger' | 'warn' | 'success' | 'secondary' {
    switch (coverTone(cover.status)) {
      case 'danger':
        return 'danger';
      case 'warning':
        return 'warn';
      case 'success':
        return 'success';
      default:
        return 'secondary';
    }
  }

  protected coverLabel(cover: Item360Cover): string {
    const status = this.translate.instant(`item360.cover.status.${cover.status}`);
    return cover.coverDays === null ? status : `${status} · ${cover.coverDays} ${this.translate.instant('item360.cover.days')}`;
  }

  protected movementLabel(type: string): string {
    return movementLabelKey(type);
  }

  private toEntry(m: Item360Movement): TimelineEntry {
    const detail = [m.lotNumber ? `${this.translate.instant('item360.lots.number')} ${m.lotNumber}` : null, m.referenceNumber, m.reasonCode]
      .filter((x): x is string => !!x)
      .join(' · ');
    return {
      id: m.id,
      kind: m.type,
      kindLabel: m.warehouseCode,
      icon: m.isInbound ? 'pi-arrow-down-left' : 'pi-arrow-up-right',
      tone: m.isInbound ? 'success' : 'warning',
      title: `${this.translate.instant(movementLabelKey(m.type))} ${m.isInbound ? '+' : '−'}${m.quantity}`,
      detail: detail || null,
      at: m.occurredAt,
    };
  }

  protected lotTone(lot: Item360Lot): 'danger' | 'warn' | 'secondary' {
    return lotTone(lot, this.expiringWithinDays);
  }

  protected lotLabel(lot: Item360Lot): string {
    if (lot.isRecallBlocked) {
      return 'item360.lots.blocked';
    }
    if (lot.daysUntilExpiry !== null && lot.daysUntilExpiry < 0) {
      return 'item360.lots.expired';
    }
    return lot.daysUntilExpiry !== null && lot.daysUntilExpiry <= this.expiringWithinDays ? 'item360.lots.expiringSoon' : 'item360.lots.ok';
  }

  /** Server routes are absolute (`/inventory/...`); the router is rooted at `/inventory/`. */
  protected toAppRoute(route: string): string {
    return route.startsWith('/inventory/') ? route.slice('/inventory'.length) : route;
  }

  /**
   * Item 360 for a medication also shows what each pharmacy location can dispense (HIS-072). Asked
   * only for drug items and only of a user who holds the pharmacy stock permission; a failure
   * (the pharmacy module absent, say) leaves the section out rather than the page broken.
   */
  private loadPharmacyAvailability(itemId: string, isDrug: boolean): void {
    if (!isDrug || !this.permissionService.hasPermission('pharmacy:stock:read')) {
      return;
    }

    this.pharmacyService.forItem(itemId).subscribe({
      next: (rows) => this.pharmacyAvailability.set(rows),
      error: () => this.pharmacyAvailability.set(null),
    });
  }

  protected load(): void {
    const id = this.itemId();
    if (!id) {
      return;
    }
    this.loading.set(true);
    this.loadError.set(false);
    this.pharmacyAvailability.set(null);
    this.itemService.get360(id, 50, this.expiringWithinDays).subscribe({
      next: (data) => {
        this.data.set(data);
        this.loading.set(false);
        this.loadPharmacyAvailability(data.item.id, data.item.type === 'Drug');
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      },
    });
  }
}
