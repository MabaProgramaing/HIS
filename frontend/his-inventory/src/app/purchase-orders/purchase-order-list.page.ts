import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { PurchaseOrderStatus, PurchaseOrderSummary } from './purchase-order.models';
import { PurchaseOrderService } from './purchase-order.service';

const STATUS_SEVERITY: Record<PurchaseOrderStatus, 'secondary' | 'info' | 'success' | 'warn' | 'danger'> = {
  Draft: 'secondary',
  Submitted: 'info',
  Approved: 'info',
  PartiallyReceived: 'warn',
  Received: 'success',
  Cancelled: 'danger',
};

@Component({
  selector: 'his-inventory-purchase-order-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, RouterLink, InventoryNavComponent, DatePipe, ButtonModule, TableModule, TagModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="purchase-order-list">
        <header class="purchase-order-list__header">
          <h1>Purchase Orders</h1>
          <p-button icon="pi pi-plus" label="New Purchase Order" routerLink="/purchase-orders/new" />
        </header>

        <p-table [value]="orders()" [loading]="loading()" dataKey="id" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>Number</th>
              <th>Supplier</th>
              <th>Warehouse</th>
              <th>Status</th>
              <th>Created</th>
            </tr>
          </ng-template>
          <ng-template #body let-order>
            <tr (click)="open(order)" class="purchase-order-list__row">
              <td>{{ order.number }}</td>
              <td>{{ order.supplierName }}</td>
              <td>{{ order.warehouseName }}</td>
              <td><p-tag [severity]="severity(order.status)" [value]="order.status" /></td>
              <td>{{ order.createdAt | date: 'short' }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="5">
                <div class="purchase-order-list__empty">
                  <i class="pi pi-file purchase-order-list__empty-icon" aria-hidden="true"></i>
                  <p class="purchase-order-list__empty-title">No purchase orders yet</p>
                </div>
              </td>
            </tr>
          </ng-template>
        </p-table>

        @if (hasMore()) {
          <div class="purchase-order-list__load-more">
            <p-button
              severity="secondary"
              [outlined]="true"
              [loading]="loading()"
              label="Load more"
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

  protected readonly orders = signal<PurchaseOrderSummary[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  private nextCursor: string | null = null;

  constructor() {
    this.load(true);
  }

  protected severity(status: PurchaseOrderStatus): 'secondary' | 'info' | 'success' | 'warn' | 'danger' {
    return STATUS_SEVERITY[status];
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

    this.purchaseOrderService.list(null, this.nextCursor).subscribe({
      next: (page) => {
        this.orders.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load purchase orders.');
        this.loading.set(false);
      },
    });
  }
}
