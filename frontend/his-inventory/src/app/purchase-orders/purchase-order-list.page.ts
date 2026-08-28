import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { Subject, debounceTime } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { PURCHASE_ORDER_STATUS_SEVERITY, PurchaseOrderStatus, PurchaseOrderSummary, TagSeverity } from './purchase-order.models';
import { PurchaseOrderService } from './purchase-order.service';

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
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    FormsModule,
    ButtonModule,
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
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="purchase-order-list">
        <header class="purchase-order-list__header">
          <div>
            <h1>{{ 'purchaseOrders.list.title' | translate }}</h1>
            <p class="purchase-order-list__subtitle">{{ 'purchaseOrders.list.subtitle' | translate }}</p>
          </div>
          @if (permissionService.hasPermission('inventory:purchase-orders:write')) {
            <p-button icon="pi pi-plus" [label]="'purchaseOrders.list.newButton' | translate" routerLink="/purchase-orders/new" />
          }
        </header>

        <div class="inventory-kpi-grid">
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-shopping-cart" aria-hidden="true"></i></span>
              {{ 'purchaseOrders.list.totalOrders' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().total }}</span>
          </div>
          <div class="inventory-kpi-card inventory-kpi-card--warning">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-clock" aria-hidden="true"></i></span>
              {{ 'purchaseOrders.list.pendingApproval' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().pendingApproval }}</span>
          </div>
          <div class="inventory-kpi-card inventory-kpi-card--success">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
              {{ 'purchaseOrders.list.received' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().received }}</span>
          </div>
          <div class="inventory-kpi-card">
            <span class="inventory-kpi-card__label">
              <span class="inventory-kpi-card__icon"><i class="pi pi-file-edit" aria-hidden="true"></i></span>
              {{ 'purchaseOrders.list.totalDrafts' | translate }}
            </span>
            <span class="inventory-kpi-card__value">{{ kpis().drafts }}</span>
          </div>
        </div>

        <div class="purchase-order-list__filters">
          <p-iconfield class="purchase-order-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'purchaseOrders.list.searchPlaceholder' | translate"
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
            [placeholder]="'purchaseOrders.list.statusAll' | translate"
          />
        </div>

        <div class="purchase-order-list__card">
          <p-table [value]="orders()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                <th>{{ 'common.supplier' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th>{{ 'purchaseOrders.list.columnCreated' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-order>
              <tr (click)="open(order)" class="purchase-order-list__row">
                <td>{{ order.number }}</td>
                <td>{{ order.supplierName | localizedName: order.supplierArabicName }}</td>
                <td>{{ order.warehouseName | localizedName: order.warehouseArabicName }}</td>
                <td><p-tag [severity]="severity(order.status)" [value]="statusLabel(order.status)" /></td>
                <td>{{ order.createdAt | date: 'short' }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="5">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-file" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'purchaseOrders.list.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'purchaseOrders.list.emptySubtitle' | translate }}</p>
                    @if (permissionService.hasPermission('inventory:purchase-orders:write')) {
                      <p-button icon="pi pi-plus" [label]="'purchaseOrders.list.createButton' | translate" routerLink="/purchase-orders/new" />
                    }
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>

        @if (hasMore()) {
          <div class="purchase-order-list__load-more">
            <p-button
              severity="secondary"
              [outlined]="true"
              [loading]="loading()"
              [label]="'items.list.loadMore' | translate"
              (onClick)="loadMore()"
            />
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './purchase-order-list.page.scss',
})
export class PurchaseOrderListPage {
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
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
  protected readonly search = signal('');
  protected readonly status = signal<PurchaseOrderStatus | null>(null);

  protected readonly kpis = computed(() => {
    const orders = this.orders();
    return {
      total: orders.length,
      pendingApproval: orders.filter((order) => order.status === 'Submitted').length,
      received: orders.filter((order) => order.status === 'Received').length,
      drafts: orders.filter((order) => order.status === 'Draft').length,
    };
  });

  private readonly searchChanged = new Subject<string>();
  private nextCursor: string | null = null;

  constructor() {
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
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('purchaseOrders.list.loadError'));
        this.loading.set(false);
      },
    });
  }
}
