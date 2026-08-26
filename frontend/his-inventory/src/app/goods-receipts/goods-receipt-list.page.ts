import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { GoodsReceiptSummary } from '../purchase-orders/goods-receipt.models';
import { GoodsReceiptService } from '../purchase-orders/goods-receipt.service';

@Component({
  selector: 'his-inventory-goods-receipt-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    InventoryNavComponent,
    DatePipe,
    ButtonModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="goods-receipt-list">
        <header class="goods-receipt-list__header">
          <div>
            <h1>Goods Receipts</h1>
            <p class="goods-receipt-list__subtitle">Review goods received against approved purchase orders.</p>
          </div>
        </header>

        <div class="goods-receipt-list__filters">
          <p-iconfield class="goods-receipt-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              placeholder="Search by receipt or reference number..."
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>
        </div>

        <div class="goods-receipt-list__card">
          <p-table [value]="receipts()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>Number</th>
                <th>Purchase Order</th>
                <th>Supplier</th>
                <th>Warehouse</th>
                <th>Reference</th>
                <th>Received</th>
                <th>Status</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-receipt>
              <tr (click)="open(receipt)" class="goods-receipt-list__row">
                <td>{{ receipt.number }}</td>
                <td>{{ receipt.purchaseOrderNumber }}</td>
                <td>{{ receipt.supplierName }}</td>
                <td>{{ receipt.warehouseName }}</td>
                <td>{{ receipt.referenceNumber || '—' }}</td>
                <td>{{ receipt.receivedAt | date: 'short' }}</td>
                <td><p-tag [severity]="receipt.status === 'Voided' ? 'danger' : 'success'" [value]="receipt.status" /></td>
                <td (click)="$event.stopPropagation()">
                  @if (receipt.status === 'Posted') {
                    <p-button
                      severity="danger"
                      [text]="true"
                      [loading]="voidingId() === receipt.id"
                      label="Void"
                      (onClick)="voidReceipt(receipt)"
                    />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="8">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-inbox" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">No goods receipts found</p>
                    <p class="inventory-empty__subtitle">Receive against an approved purchase order to create one.</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>

        @if (hasMore()) {
          <div class="goods-receipt-list__load-more">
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
  styleUrl: './goods-receipt-list.page.scss',
})
export class GoodsReceiptListPage {
  private readonly goodsReceiptService = inject(GoodsReceiptService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly router = inject(Router);

  protected readonly receipts = signal<GoodsReceiptSummary[]>([]);
  protected readonly search = signal('');
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly voidingId = signal<string | null>(null);

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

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
    this.router.navigate(['/purchase-orders', receipt.purchaseOrderId]);
  }

  protected async voidReceipt(receipt: GoodsReceiptSummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Void goods receipt',
      message: 'This posts a reversing entry, it does not delete the receipt. Continue?',
      confirmLabel: 'Void Receipt',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.voidingId.set(receipt.id);

    this.goodsReceiptService.void(receipt.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Goods receipt voided.');
        this.voidingId.set(null);
        this.load(true);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? 'Failed to void goods receipt.');
        this.voidingId.set(null);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.receipts.set([]);
    }

    this.loading.set(true);

    this.goodsReceiptService.list(this.search() || null, this.nextCursor).subscribe({
      next: (page) => {
        this.receipts.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load goods receipts.');
        this.loading.set(false);
      },
    });
  }
}
