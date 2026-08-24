import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { Subject, debounceTime } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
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

const STATUS_OPTIONS: { label: string; value: PurchaseOrderStatus | null }[] = [
  { label: 'All statuses', value: null },
  { label: 'Draft', value: 'Draft' },
  { label: 'Submitted', value: 'Submitted' },
  { label: 'Approved', value: 'Approved' },
  { label: 'Partially Received', value: 'PartiallyReceived' },
  { label: 'Received', value: 'Received' },
  { label: 'Cancelled', value: 'Cancelled' },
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
  ],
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

        <div class="purchase-order-list__filters">
          <p-iconfield class="purchase-order-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              placeholder="Search by PO number..."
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
            placeholder="All statuses"
          />
        </div>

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
                  <p class="purchase-order-list__empty-title">No purchase orders found</p>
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

  protected readonly statusOptions = STATUS_OPTIONS;

  protected readonly orders = signal<PurchaseOrderSummary[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly search = signal('');
  protected readonly status = signal<PurchaseOrderStatus | null>(null);

  private readonly searchChanged = new Subject<string>();
  private nextCursor: string | null = null;

  constructor() {
    this.load(true);

    this.searchChanged.pipe(debounceTime(300)).subscribe((search) => {
      this.search.set(search);
      this.load(true);
    });
  }

  protected severity(status: PurchaseOrderStatus): 'secondary' | 'info' | 'success' | 'warn' | 'danger' {
    return STATUS_SEVERITY[status];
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
        this.toastService.error('Failed to load purchase orders.');
        this.loading.set(false);
      },
    });
  }
}
