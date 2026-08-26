import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  PermissionService,
  PrintableDocumentComponent,
  ToastService,
} from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { GoodsReceipt, GoodsReceiptSummary } from '../purchase-orders/goods-receipt.models';
import { GoodsReceiptService } from '../purchase-orders/goods-receipt.service';

@Component({
  selector: 'his-inventory-goods-receipt-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    TableModule,
    TagModule,
    PrintableDocumentComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav class="no-print">
        <his-inventory-nav />
      </div>

      <div class="goods-receipt-list no-print">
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
                  <p-button
                    severity="secondary"
                    [text]="true"
                    icon="pi pi-print"
                    [loading]="printingId() === receipt.id"
                    label="Print"
                    (onClick)="printReceipt(receipt)"
                  />
                  @if (receipt.status === 'Posted' && permissionService.hasPermission('inventory:goods-receipts:write')) {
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

      @if (printReceiptData(); as receipt) {
        <div class="print-only">
          <gl-printable-document title="Goods Receipt {{ receipt.number }}" [subtitle]="receipt.status">
            <dl class="goods-receipt-list__print-meta">
              <dt>Purchase Order</dt>
              <dd>{{ receipt.purchaseOrderNumber }}</dd>
              <dt>Supplier</dt>
              <dd>{{ receipt.supplierName }}</dd>
              <dt>Warehouse</dt>
              <dd>{{ receipt.warehouseName }}</dd>
              <dt>Received At</dt>
              <dd>{{ receipt.receivedAt | date: 'medium' }}</dd>
              <dt>Reference</dt>
              <dd>{{ receipt.referenceNumber || '—' }}</dd>
            </dl>

            <table class="goods-receipt-list__print-table">
              <thead>
                <tr>
                  <th>Item</th>
                  <th>Received Qty</th>
                  <th>Bonus</th>
                  <th>Unit Cost</th>
                  <th>Lot Number</th>
                  <th>Expiry Date</th>
                </tr>
              </thead>
              <tbody>
                @for (line of receipt.lines; track line.id) {
                  <tr>
                    <td>{{ line.itemCode }}</td>
                    <td>{{ line.quantity }}</td>
                    <td>{{ line.bonusQuantity ?? '—' }}</td>
                    <td>{{ line.unitCost !== null ? (line.unitCost | number: '1.2-2') : '—' }}</td>
                    <td>Not recorded per line</td>
                    <td>Not recorded per line</td>
                  </tr>
                }
              </tbody>
            </table>
            <p class="goods-receipt-list__print-note">
              Lot number and expiry date are captured on receipt but not currently stored per goods-receipt
              line for retrieval here -- see doc.md for details.
            </p>
          </gl-printable-document>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: './goods-receipt-list.page.scss',
})
export class GoodsReceiptListPage {
  private readonly goodsReceiptService = inject(GoodsReceiptService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly router = inject(Router);
  protected readonly permissionService = inject(PermissionService);

  protected readonly receipts = signal<GoodsReceiptSummary[]>([]);
  protected readonly search = signal('');
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly voidingId = signal<string | null>(null);
  protected readonly printingId = signal<string | null>(null);
  protected readonly printReceiptData = signal<GoodsReceipt | null>(null);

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
        this.toastService.error('Failed to load goods receipt for printing.');
        this.printingId.set(null);
      },
    });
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
