import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { PurchaseOrderSummary } from './purchase-order.models';
import { PurchaseOrderService } from './purchase-order.service';

@Component({
  selector: 'his-inventory-purchase-order-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, RouterLink, TableModule, TagModule, InventoryNavComponent, DatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="purchase-order-list">
        <header class="purchase-order-list__header">
          <h1>Purchase Orders</h1>
          <gl-button routerLink="/purchase-orders/new">New Purchase Order</gl-button>
        </header>

        <p-table [value]="orders()" [loading]="loading()" [rowHover]="true">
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
              <td><p-tag [severity]="statusSeverity(order.status)" [value]="order.status" [rounded]="true" /></td>
              <td>{{ order.createdAt | date: 'short' }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="5">No purchase orders yet.</td></tr>
          </ng-template>
        </p-table>

        @if (hasMore()) {
          <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
        }
      </div>
    </gl-app-shell-layout>
  `,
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

  protected loadMore(): void {
    this.load(false);
  }

  protected open(order: PurchaseOrderSummary): void {
    this.router.navigate(['/purchase-orders', order.id]);
  }

  protected statusSeverity(status: string): 'secondary' | 'info' | 'success' | 'warn' | 'danger' {
    switch (status) {
      case 'Draft':
        return 'secondary';
      case 'Submitted':
        return 'info';
      case 'Approved':
        return 'success';
      case 'PartiallyReceived':
        return 'warn';
      case 'Received':
        return 'success';
      case 'Cancelled':
        return 'danger';
      default:
        return 'secondary';
    }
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
