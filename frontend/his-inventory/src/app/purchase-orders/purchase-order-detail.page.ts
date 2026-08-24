import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  ToastService,
} from '@greenland/his-shared';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { GoodsReceiptService } from './goods-receipt.service';
import { PurchaseOrder, PurchaseOrderLine } from './purchase-order.models';
import { PurchaseOrderService } from './purchase-order.service';

@Component({
  selector: 'his-inventory-purchase-order-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    TableModule,
    TagModule,
    InventoryNavComponent,
    DatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      @if (order(); as order) {
        <div class="purchase-order-detail">
          <header class="purchase-order-detail__header">
            <h1>{{ order.number }}</h1>
            <p-tag [value]="order.status" [rounded]="true" />
          </header>

          <dl class="purchase-order-detail__meta">
            <dt>Supplier</dt>
            <dd>{{ order.supplierName }}</dd>
            <dt>Warehouse</dt>
            <dd>{{ order.warehouseName }}</dd>
            <dt>Created</dt>
            <dd>{{ order.createdAt | date: 'medium' }}</dd>
          </dl>

          <div class="purchase-order-detail__actions">
            @if (order.status === 'Draft') {
              <gl-button [loading]="actioning()" (pressed)="submit(order.id)">Submit</gl-button>
              <gl-button variant="danger" [loading]="actioning()" (pressed)="cancel(order.id)">Cancel</gl-button>
            }
            @if (order.status === 'Submitted') {
              <gl-button [loading]="actioning()" (pressed)="approve(order.id)">Approve</gl-button>
              <gl-button variant="danger" [loading]="actioning()" (pressed)="cancel(order.id)">Cancel</gl-button>
            }
            @if (order.status === 'Approved' || order.status === 'PartiallyReceived') {
              <gl-button variant="danger" [loading]="actioning()" (pressed)="cancel(order.id)">Cancel</gl-button>
            }
          </div>

          <p-table [value]="order.lines">
            <ng-template #header>
              <tr>
                <th>Item</th>
                <th>Ordered</th>
                <th>Received</th>
                <th>Remaining</th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>{{ line.itemCode }}</td>
                <td>{{ line.orderedQuantity }}</td>
                <td>{{ line.receivedQuantity }}</td>
                <td>{{ line.orderedQuantity - line.receivedQuantity }}</td>
              </tr>
            </ng-template>
          </p-table>

          @if (canReceive(order)) {
            <section class="purchase-order-detail__receive">
              <h2>Receive Goods</h2>

              <form [formGroup]="receiveForm" (ngSubmit)="receiveGoods(order.id)">
                <gl-input label="Reference Number" formControlName="referenceNumber" />

                <div formArrayName="lines">
                  @for (lineGroup of receiveLines.controls; track $index; let i = $index) {
                    <div [formGroupName]="i" class="purchase-order-detail__receive-line">
                      <span>{{ remainingLines()[i].itemCode }} (remaining: {{ remainingLines()[i].remaining }})</span>
                      <gl-input label="Quantity" type="number" formControlName="quantity" />
                    </div>
                  }
                </div>

                <gl-button [loading]="receiving()" [disabled]="receiveForm.invalid" (pressed)="receiveGoods(order.id)">
                  Confirm Receipt
                </gl-button>
              </form>
            </section>
          }
        </div>
      } @else {
        <p>Loading...</p>
      }
    </gl-app-shell-layout>
  `,
})
export class PurchaseOrderDetailPage {
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly goodsReceiptService = inject(GoodsReceiptService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly order = signal<PurchaseOrder | null>(null);
  protected readonly actioning = signal(false);
  protected readonly receiving = signal(false);

  protected readonly remainingLines = computed(() => {
    const order = this.order();

    if (!order) {
      return [];
    }

    return order.lines
      .filter((line) => line.receivedQuantity < line.orderedQuantity)
      .map((line) => ({ ...line, remaining: line.orderedQuantity - line.receivedQuantity }));
  });

  protected readonly receiveForm = this.formBuilder.nonNullable.group({
    referenceNumber: [''],
    lines: this.formBuilder.array<ReturnType<typeof this.createReceiveLineGroup>>([]),
  });

  protected get receiveLines(): FormArray {
    return this.receiveForm.controls.lines;
  }

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    }
  }

  protected canReceive(order: PurchaseOrder): boolean {
    return order.status === 'Approved' || order.status === 'PartiallyReceived';
  }

  protected submit(id: string): void {
    this.actioning.set(true);

    this.purchaseOrderService.submit(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Purchase order submitted.');
        this.load(id);
      },
      error: () => {
        this.toastService.error('Failed to submit purchase order.');
        this.actioning.set(false);
      },
    });
  }

  protected approve(id: string): void {
    this.actioning.set(true);

    this.purchaseOrderService.approve(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Purchase order approved.');
        this.load(id);
      },
      error: () => {
        this.toastService.error('Failed to approve purchase order.');
        this.actioning.set(false);
      },
    });
  }

  protected async cancel(id: string): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Cancel purchase order',
      message: 'Cancel this purchase order? This cannot be undone.',
      confirmLabel: 'Cancel Order',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.actioning.set(true);

    this.purchaseOrderService.cancel(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Purchase order cancelled.');
        this.load(id);
      },
      error: () => {
        this.toastService.error('Failed to cancel purchase order.');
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
      .map((line, index) => ({ purchaseOrderLineId: remaining[index].id, quantity: line.quantity }))
      .filter((line) => line.quantity > 0);

    if (lines.length === 0) {
      this.toastService.error('Enter a quantity for at least one line.');
      return;
    }

    this.receiving.set(true);

    this.goodsReceiptService
      .create({ purchaseOrderId, referenceNumber: value.referenceNumber || null, lines }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success('Goods receipt confirmed.');
          this.receiving.set(false);
          this.load(purchaseOrderId);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? 'Failed to confirm goods receipt.');
          this.receiving.set(false);
        },
      });
  }

  private createReceiveLineGroup() {
    return this.formBuilder.nonNullable.group({
      quantity: [0, [Validators.min(0)]],
    });
  }

  private load(id: string): void {
    this.actioning.set(false);

    this.purchaseOrderService.getById(id).subscribe({
      next: (order) => {
        this.order.set(order);
        this.rebuildReceiveForm(order);
      },
      error: () => this.toastService.error('Failed to load purchase order.'),
    });
  }

  private rebuildReceiveForm(order: PurchaseOrder): void {
    this.receiveForm.controls.referenceNumber.reset('');

    const remaining = order.lines.filter((line: PurchaseOrderLine) => line.receivedQuantity < line.orderedQuantity);

    this.receiveLines.clear();
    remaining.forEach(() => this.receiveLines.push(this.createReceiveLineGroup()));
  }
}
