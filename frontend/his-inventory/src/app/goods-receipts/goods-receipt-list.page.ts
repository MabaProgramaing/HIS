import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ConfirmDialogService, LocalizedNamePipe, PermissionService, PrintableDocumentComponent, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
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
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav class="no-print">
        <his-inventory-nav />
      </div>

      <div class="goods-receipt-list no-print">
        <header class="goods-receipt-list__header">
          <div>
            <h1>{{ 'nav.goodsReceipts' | translate }}</h1>
            <p class="goods-receipt-list__subtitle">{{ 'goodsReceipts.list.subtitle' | translate }}</p>
          </div>
        </header>

        <div class="goods-receipt-list__filters">
          <p-iconfield class="goods-receipt-list__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'goodsReceipts.list.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>
        </div>

        <div class="goods-receipt-list__card">
          <p-table [value]="receipts()" [loading]="loading()" dataKey="id" styleClass="inventory-table" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'purchaseOrders.list.columnNumber' | translate }}</th>
                <th>{{ 'goodsReceipts.list.purchaseOrder' | translate }}</th>
                <th>{{ 'common.supplier' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th>{{ 'warehouseTransfers.detail.reference' | translate }}</th>
                <th>{{ 'goodsReceipts.list.received' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-receipt>
              <tr (click)="open(receipt)" class="goods-receipt-list__row">
                <td>{{ receipt.number }}</td>
                <td>{{ receipt.purchaseOrderNumber }}</td>
                <td>{{ receipt.supplierName | localizedName: receipt.supplierArabicName }}</td>
                <td>{{ receipt.warehouseName | localizedName: receipt.warehouseArabicName }}</td>
                <td>{{ receipt.referenceNumber || '—' }}</td>
                <td>{{ receipt.receivedAt | date: 'short' }}</td>
                <td>
                  <p-tag
                    [severity]="receipt.status === 'Voided' ? 'danger' : 'success'"
                    [value]="(receipt.status === 'Voided' ? 'warehouseTransfers.list.statusVoided' : 'goodsReceipts.list.statusPosted') | translate"
                  />
                </td>
                <td (click)="$event.stopPropagation()">
                  <p-button
                    severity="secondary"
                    [text]="true"
                    icon="pi pi-print"
                    [loading]="printingId() === receipt.id"
                    [label]="'goodsReceipts.list.print' | translate"
                    (onClick)="printReceipt(receipt)"
                  />
                  @if (receipt.status === 'Posted' && permissionService.hasPermission('inventory:goods-receipts:write')) {
                    <p-button
                      severity="danger"
                      [text]="true"
                      [loading]="voidingId() === receipt.id"
                      [label]="'warehouseTransfers.list.void' | translate"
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
                    <p class="inventory-empty__title">{{ 'goodsReceipts.list.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'goodsReceipts.list.emptySubtitle' | translate }}</p>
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
              [label]="'items.list.loadMore' | translate"
              (onClick)="loadMore()"
            />
          </div>
        }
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
                    <td>{{ 'goodsReceipts.list.notRecordedPerLine' | translate }}</td>
                    <td>{{ 'goodsReceipts.list.notRecordedPerLine' | translate }}</td>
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
    </gl-app-shell-layout>
  `,
  styleUrl: './goods-receipt-list.page.scss',
})
export class GoodsReceiptListPage {
  private readonly goodsReceiptService = inject(GoodsReceiptService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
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
      message: this.translate.instant('goodsReceipts.list.voidConfirmMessage'),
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
        this.toastService.error(this.translate.instant('goodsReceipts.list.loadError'));
        this.loading.set(false);
      },
    });
  }
}
