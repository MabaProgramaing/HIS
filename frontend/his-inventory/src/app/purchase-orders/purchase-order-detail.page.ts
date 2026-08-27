import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, LocalizedNamePipe, PermissionService, PrintableDocumentComponent, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { GoodsReceiptService } from './goods-receipt.service';
import { PURCHASE_ORDER_STATUS_SEVERITY, PurchaseOrder, PurchaseOrderLine, PurchaseOrderStatus, TagSeverity } from './purchase-order.models';
import { PurchaseOrderService } from './purchase-order.service';

@Component({
  selector: 'his-inventory-purchase-order-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ReactiveFormsModule,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DatePickerModule,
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

      @if (order(); as order) {
        <div class="purchase-order-detail no-print">
          <p-button
            severity="secondary"
            [text]="true"
            icon="pi pi-arrow-left"
            [label]="'purchaseOrders.form.backToOrders' | translate"
            routerLink="/purchase-orders"
          />

          <header class="purchase-order-detail__header">
            <div class="purchase-order-detail__title-row">
              <h1>{{ order.number }}</h1>
              <p-tag class="purchase-order-detail__status" [severity]="severity(order.status)" [value]="statusLabel(order.status)" />
            </div>

            <dl class="purchase-order-detail__meta">
              <dt>{{ 'common.supplier' | translate }}</dt>
              <dd>{{ order.supplierName | localizedName: order.supplierArabicName }}</dd>
              <dt>{{ 'common.warehouse' | translate }}</dt>
              <dd>{{ order.warehouseName | localizedName: order.warehouseArabicName }}</dd>
              <dt>{{ 'warehouseTransfers.detail.created' | translate }}</dt>
              <dd>{{ order.createdAt | date: 'medium' }}</dd>
            </dl>

            <div class="purchase-order-detail__actions">
              <p-button
                severity="secondary"
                [outlined]="true"
                icon="pi pi-print"
                [label]="'goodsReceipts.list.print' | translate"
                (onClick)="print()"
              />
              @if (order.status === 'Draft') {
                @if (permissionService.hasPermission('inventory:purchase-orders:update')) {
                  <p-button
                    severity="secondary"
                    [outlined]="true"
                    icon="pi pi-pencil"
                    [label]="'common.edit' | translate"
                    [routerLink]="['/purchase-orders', order.id, 'edit']"
                  />
                }
                @if (permissionService.hasPermission('inventory:purchase-orders:write')) {
                  <p-button [loading]="actioning()" [label]="'purchaseOrders.detail.submit' | translate" (onClick)="submit(order.id)" />
                  <p-button severity="danger" [outlined]="true" [loading]="actioning()" [label]="'common.cancel' | translate" (onClick)="cancel(order.id)" />
                }
              }
              @if (order.status === 'Submitted' && permissionService.hasPermission('inventory:purchase-orders:write')) {
                <p-button [loading]="actioning()" [label]="'purchaseOrders.detail.approve' | translate" (onClick)="approve(order.id)" />
                <p-button severity="danger" [outlined]="true" [loading]="actioning()" [label]="'common.cancel' | translate" (onClick)="cancel(order.id)" />
              }
              @if (
                (order.status === 'Approved' || order.status === 'PartiallyReceived') &&
                permissionService.hasPermission('inventory:purchase-orders:write')
              ) {
                <p-button severity="danger" [outlined]="true" [loading]="actioning()" [label]="'common.cancel' | translate" (onClick)="cancel(order.id)" />
              }
            </div>
          </header>

          <div class="purchase-order-detail__section-title">{{ 'purchaseOrders.detail.orderLines' | translate }}</div>

          <div class="purchase-order-detail__card">
            <p-table [value]="order.lines" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'purchaseOrders.detail.ordered' | translate }}</th>
                  <th>{{ 'goodsReceipts.list.bonus' | translate }}</th>
                  <th>{{ 'purchaseOrders.detail.received' | translate }}</th>
                  <th>{{ 'purchaseOrders.detail.remaining' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.itemCode }}</td>
                  <td>{{ line.orderedQuantity }}</td>
                  <td>{{ line.bonusQuantity ?? '—' }}</td>
                  <td>{{ line.receivedQuantity }}</td>
                  <td>{{ line.orderedQuantity + (line.bonusQuantity ?? 0) - line.receivedQuantity }}</td>
                </tr>
              </ng-template>
            </p-table>
          </div>

          @if (canReceive(order) && permissionService.hasPermission('inventory:goods-receipts:write')) {
            <p-card [header]="'purchaseOrders.detail.receiveGoods' | translate">
              <p class="purchase-order-detail__section-hint">
                {{ 'purchaseOrders.detail.receiveGoodsHint' | translate }}
              </p>
              <form [formGroup]="receiveForm" (ngSubmit)="receiveGoods(order.id)" class="purchase-order-detail__receive-form">
                <label class="purchase-order-detail__field" for="po-detail-reference">
                  {{ 'warehouseTransfers.form.referenceNumber' | translate }}
                  <input id="po-detail-reference" pInputText formControlName="referenceNumber" />
                </label>

                <div formArrayName="lines">
                  @for (lineGroup of receiveLines.controls; track $index; let i = $index) {
                    <div [formGroupName]="i" class="purchase-order-detail__receive-line">
                      <span>{{ remainingLines()[i].itemCode }} ({{ 'purchaseOrders.detail.remaining' | translate }}: {{ remainingLines()[i].remaining }})</span>

                      <label class="purchase-order-detail__checkbox" [attr.for]="'po-detail-line-cartons-' + i">
                        <p-checkbox [inputId]="'po-detail-line-cartons-' + i" formControlName="enterInCartons" [binary]="true" />
                        {{ 'purchaseOrders.detail.byCarton' | translate }}
                      </label>

                      @if (lineGroup.value.enterInCartons) {
                        <label class="purchase-order-detail__field" [attr.for]="'po-detail-line-qty-ctn-' + i">
                          {{ 'purchaseOrders.form.quantityCartons' | translate }}
                          <input [id]="'po-detail-line-qty-ctn-' + i" pInputText type="number" formControlName="quantityInCartons" />
                        </label>
                        @if (!itemHasCartonFactor(i)) {
                          <span class="purchase-order-detail__error">{{ 'purchaseOrders.form.noCartonFactor' | translate }}</span>
                        }
                      } @else {
                        <label class="purchase-order-detail__field" [attr.for]="'po-detail-line-qty-' + i">
                          {{ 'common.quantity' | translate }}
                          <input [id]="'po-detail-line-qty-' + i" pInputText type="number" formControlName="quantity" />
                        </label>
                      }

                      <label class="purchase-order-detail__field" [attr.for]="'po-detail-line-bonus-' + i">
                        {{ 'purchaseOrders.form.bonusQuantity' | translate }}
                        <input
                          [id]="'po-detail-line-bonus-' + i"
                          pInputText
                          type="number"
                          min="0"
                          formControlName="bonusQuantity"
                          [placeholder]="'purchaseOrders.form.bonusQuantityPlaceholder' | translate"
                        />
                      </label>
                      @if (lineRequiresLot(i)) {
                        <label class="purchase-order-detail__field" [attr.for]="'po-detail-line-lot-' + i">
                          {{ 'purchaseOrders.detail.lotBatchNumber' | translate }} <span class="purchase-order-detail__required" aria-hidden="true">*</span>
                          <input [id]="'po-detail-line-lot-' + i" pInputText formControlName="lotNumber" />
                        </label>
                      }
                      @if (lineRequiresExpiry(i)) {
                        <label class="purchase-order-detail__field" [attr.for]="'po-detail-line-expiry-' + i">
                          {{ 'issues.form.expiryDate' | translate }} <span class="purchase-order-detail__required" aria-hidden="true">*</span>
                          <p-datepicker [inputId]="'po-detail-line-expiry-' + i" formControlName="expiryDate" dateFormat="yy-mm-dd" />
                        </label>
                      }
                    </div>
                  }
                </div>

                <p-button
                  type="submit"
                  [loading]="receiving()"
                  [disabled]="receiveForm.invalid"
                  [label]="'purchaseOrders.detail.confirmReceipt' | translate"
                />
              </form>
            </p-card>
          }
        </div>

        <div class="print-only">
          <gl-printable-document [title]="printTitle(order)" [subtitle]="statusLabel(order.status)">
            <dl class="purchase-order-detail__print-meta">
              <dt>{{ 'common.supplier' | translate }}</dt>
              <dd>{{ order.supplierName | localizedName: order.supplierArabicName }}</dd>
              <dt>{{ 'common.warehouse' | translate }}</dt>
              <dd>{{ order.warehouseName | localizedName: order.warehouseArabicName }}</dd>
              <dt>{{ 'warehouseTransfers.detail.created' | translate }}</dt>
              <dd>{{ order.createdAt | date: 'medium' }}</dd>
            </dl>

            <table class="purchase-order-detail__print-table">
              <thead>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'purchaseOrders.detail.ordered' | translate }}</th>
                  <th>{{ 'goodsReceipts.list.bonus' | translate }}</th>
                  <th>{{ 'stockValuation.unitCost' | translate }}</th>
                  <th>{{ 'purchaseOrders.detail.lineTotal' | translate }}</th>
                </tr>
              </thead>
              <tbody>
                @for (line of order.lines; track line.id) {
                  <tr>
                    <td>{{ line.itemCode }}</td>
                    <td>{{ line.orderedQuantity }}</td>
                    <td>{{ line.bonusQuantity ?? '—' }}</td>
                    <td>{{ line.unitCost !== null ? (line.unitCost | number: '1.2-2') : '—' }}</td>
                    <td>{{ line.unitCost !== null ? (line.unitCost * line.orderedQuantity | number: '1.2-2') : '—' }}</td>
                  </tr>
                }
              </tbody>
              <tfoot>
                <tr>
                  <td colspan="4">{{ 'purchaseOrders.detail.total' | translate }}</td>
                  <td>{{ orderTotal() | number: '1.2-2' }}</td>
                </tr>
              </tfoot>
            </table>
          </gl-printable-document>
        </div>
      } @else {
        <p>{{ 'common.loading' | translate }}</p>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: './purchase-order-detail.page.scss',
})
export class PurchaseOrderDetailPage {
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly goodsReceiptService = inject(GoodsReceiptService);
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  private readonly statusLabelKeyByValue: Record<PurchaseOrderStatus, string> = {
    Draft: 'purchaseOrders.list.statusDraft',
    Submitted: 'purchaseOrders.list.statusSubmitted',
    Approved: 'purchaseOrders.list.statusApproved',
    PartiallyReceived: 'purchaseOrders.list.statusPartiallyReceived',
    Received: 'purchaseOrders.list.statusReceived',
    Cancelled: 'purchaseOrders.list.statusCancelled',
  };

  protected readonly order = signal<PurchaseOrder | null>(null);
  protected readonly items = signal<Item[]>([]);
  protected readonly actioning = signal(false);
  protected readonly receiving = signal(false);

  protected readonly remainingLines = computed(() => {
    const order = this.order();

    if (!order) {
      return [];
    }

    return order.lines
      .filter((line) => line.receivedQuantity < line.orderedQuantity + (line.bonusQuantity ?? 0))
      .map((line) => ({ ...line, remaining: line.orderedQuantity + (line.bonusQuantity ?? 0) - line.receivedQuantity }));
  });

  protected readonly receiveForm = this.formBuilder.nonNullable.group({
    referenceNumber: [''],
    lines: this.formBuilder.array<ReturnType<typeof this.createReceiveLineGroup>>([]),
  });

  protected get receiveLines(): FormArray {
    return this.receiveForm.controls.lines;
  }

  constructor() {
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    }
  }

  protected readonly orderTotal = computed(() => {
    const order = this.order();

    if (!order) {
      return 0;
    }

    return order.lines.reduce((sum, line) => sum + (line.unitCost ?? 0) * line.orderedQuantity, 0);
  });

  protected severity(status: PurchaseOrderStatus): TagSeverity {
    return PURCHASE_ORDER_STATUS_SEVERITY[status];
  }

  protected statusLabel(status: PurchaseOrderStatus): string {
    return this.translate.instant(this.statusLabelKeyByValue[status]);
  }

  protected printTitle(order: PurchaseOrder): string {
    return `${this.translate.instant('purchaseOrders.detail.printTitlePrefix')} ${order.number}`;
  }

  protected print(): void {
    window.print();
  }

  protected canReceive(order: PurchaseOrder): boolean {
    return order.status === 'Approved' || order.status === 'PartiallyReceived';
  }

  protected lineRequiresLot(index: number): boolean {
    return !!this.itemForLine(index)?.lotTrackingRequired;
  }

  protected lineRequiresExpiry(index: number): boolean {
    return !!this.itemForLine(index)?.expiryTrackingRequired;
  }

  private itemForLine(index: number): Item | undefined {
    const line = this.remainingLines()[index];
    return line ? this.items().find((item) => item.id === line.itemId) : undefined;
  }

  protected itemHasCartonFactor(index: number): boolean {
    return !!this.itemForLine(index)?.unitsPerCarton;
  }

  protected submit(id: string): void {
    this.actioning.set(true);

    this.purchaseOrderService.submit(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseOrders.detail.submittedToast'));
        this.load(id);
      },
      error: () => {
        this.toastService.error(this.translate.instant('purchaseOrders.detail.submitError'));
        this.actioning.set(false);
      },
    });
  }

  protected approve(id: string): void {
    this.actioning.set(true);

    this.purchaseOrderService.approve(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseOrders.detail.approvedToast'));
        this.load(id);
      },
      error: () => {
        this.toastService.error(this.translate.instant('purchaseOrders.detail.approveError'));
        this.actioning.set(false);
      },
    });
  }

  protected async cancel(id: string): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('purchaseOrders.detail.cancelConfirmTitle'),
      message: this.translate.instant('purchaseOrders.detail.cancelConfirmMessage'),
      confirmLabel: this.translate.instant('purchaseOrders.detail.cancelConfirmLabel'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.actioning.set(true);

    this.purchaseOrderService.cancel(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseOrders.detail.cancelledToast'));
        this.load(id);
      },
      error: () => {
        this.toastService.error(this.translate.instant('purchaseOrders.detail.cancelError'));
        this.actioning.set(false);
      },
    });
  }

  protected receiveGoods(purchaseOrderId: string): void {
    if (this.receiveForm.invalid) {
      return;
    }

    const value = this.receiveForm.getRawValue();
    const remaining = this.remainingLines();

    const lines = value.lines
      .map((line, index) => ({
        purchaseOrderLineId: remaining[index].id,
        quantity: line.enterInCartons ? null : line.quantity,
        quantityInCartons: line.enterInCartons ? line.quantityInCartons : null,
        bonusQuantity: line.bonusQuantity || null,
        lotNumber: line.lotNumber || null,
        expiryDate: line.expiryDate ? this.toDateOnlyString(line.expiryDate) : null,
        index,
      }))
      .filter((line) => (line.quantity ?? 0) > 0 || (line.quantityInCartons ?? 0) > 0);

    if (lines.length === 0) {
      this.toastService.error(this.translate.instant('purchaseOrders.detail.enterQuantityError'));
      return;
    }

    for (const line of lines) {
      if (this.lineRequiresLot(line.index) && !line.lotNumber) {
        this.toastService.error(this.translate.instant('purchaseOrders.detail.lotRequiredError'));
        return;
      }

      if (this.lineRequiresExpiry(line.index) && !line.expiryDate) {
        this.toastService.error(this.translate.instant('purchaseOrders.detail.expiryRequiredError'));
        return;
      }

      if (line.quantityInCartons !== null && !this.itemHasCartonFactor(line.index)) {
        this.toastService.error(this.translate.instant('purchaseOrders.form.noCartonFactor'));
        return;
      }
    }

    this.receiving.set(true);

    const requestLines = lines.map(({ purchaseOrderLineId, quantity, quantityInCartons, bonusQuantity, lotNumber, expiryDate }) => ({
      purchaseOrderLineId,
      quantity,
      quantityInCartons,
      bonusQuantity,
      lotNumber,
      expiryDate,
    }));

    this.goodsReceiptService
      .create({ purchaseOrderId, referenceNumber: value.referenceNumber || null, lines: requestLines }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('purchaseOrders.detail.goodsReceiptConfirmedToast'));
          this.receiving.set(false);
          this.load(purchaseOrderId);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('purchaseOrders.detail.confirmReceiptError'));
          this.receiving.set(false);
        },
      });
  }

  private createReceiveLineGroup() {
    return this.formBuilder.nonNullable.group({
      enterInCartons: [false],
      quantity: [0 as number | null, [Validators.min(0)]],
      quantityInCartons: [null as number | null, [Validators.min(0)]],
      bonusQuantity: [null as number | null, [Validators.min(0)]],
      lotNumber: [''],
      expiryDate: this.formBuilder.control<Date | null>(null),
    });
  }

  private toDateOnlyString(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }

  private load(id: string): void {
    this.actioning.set(false);

    this.purchaseOrderService.getById(id).subscribe({
      next: (order) => {
        this.order.set(order);
        this.rebuildReceiveForm(order);
      },
      error: () => this.toastService.error(this.translate.instant('purchaseOrders.form.loadError')),
    });
  }

  private rebuildReceiveForm(order: PurchaseOrder): void {
    this.receiveForm.controls.referenceNumber.reset('');

    const remaining = order.lines.filter(
      (line: PurchaseOrderLine) => line.receivedQuantity < line.orderedQuantity + (line.bonusQuantity ?? 0),
    );

    this.receiveLines.clear();
    remaining.forEach(() => this.receiveLines.push(this.createReceiveLineGroup()));
  }
}
