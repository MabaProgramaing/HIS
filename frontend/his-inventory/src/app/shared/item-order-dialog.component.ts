import { ChangeDetectionStrategy, Component, computed, effect, inject, input, model, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { FieldComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { SelectModule } from 'primeng/select';
import { PurchaseOrderService } from '../purchase-orders/purchase-order.service';
import { InventoryFormDialogComponent } from './inventory-form-dialog.component';

/** The item a purchase order is being raised for. */
export interface OrderItemTarget {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  /** Null means this item has no carton size on record, so ordering in cartons is not offered. */
  readonly unitsPerCarton: number | null;
}

/** A supplier that can be ordered from, pre-mapped by the host. */
export interface OrderSupplierOption {
  readonly label: string;
  readonly value: string;
}

/**
 * Raising a purchase order for one item without leaving the page it was found on.
 *
 * <p>
 * The full purchase-order form exists and is the right place to raise an order for fifteen items
 * from one supplier. It is the wrong place to order more of the one item you are already looking
 * at: that needs a supplier, a warehouse and a quantity, and the item is already decided -- so the
 * route cost a page load, an item picker, and the loss of whichever tab and scroll position you
 * were in, to collect three values.
 * </p>
 *
 * <p>
 * Ordering in cartons is offered only when the item has a carton size on record. The server rejects
 * a carton quantity for an item with no `unitsPerCarton`, and the command takes exactly one of
 * `orderedQuantity` or `orderedQuantityInCartons` -- never both and never neither -- so the toggle
 * decides which field is sent rather than adding a second quantity.
 * </p>
 *
 * <p>
 * This leaves the order as a Draft, which is what the purchase-order form does too: approval is a
 * separate permission and a separate step, and a dialog that quietly approved its own order would
 * be worse than the navigation it replaces.
 * </p>
 */
@Component({
  selector: 'his-inventory-item-order-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    TranslatePipe,
    SelectModule,
    InputNumberModule,
    CheckboxModule,
    FieldComponent,
    InventoryFormDialogComponent,
  ],
  template: `
    <his-inventory-form-dialog
      [(visible)]="visible"
      [header]="'item360.order.title' | translate: { item: item()?.name ?? '' }"
      [saving]="saving()"
      [submitDisabled]="form.invalid"
      [error]="error()"
      [submitLabel]="'item360.order.submit' | translate"
      (submitted)="submit()"
      (cancelled)="reset()"
    >
      <div [formGroup]="form" class="gl-field-grid">
        <gl-field
          [label]="'item360.order.supplier' | translate"
          [required]="true"
          [hint]="suppliers().length === 0 ? ('item360.order.noSuppliers' | translate) : null"
          controlId="item-order-supplier"
        >
          <p-select
            inputId="item-order-supplier"
            formControlName="supplierId"
            [options]="suppliers()"
            optionLabel="label"
            optionValue="value"
            [filter]="suppliers().length > 8"
            fluid
            [placeholder]="'item360.order.supplierPlaceholder' | translate"
          />
        </gl-field>

        <gl-field [label]="'common.warehouse' | translate" [required]="true" controlId="item-order-warehouse">
          <p-select
            inputId="item-order-warehouse"
            formControlName="warehouseId"
            [options]="warehouses()"
            optionLabel="label"
            optionValue="value"
            [filter]="warehouses().length > 8"
            fluid
            [placeholder]="'item360.order.warehousePlaceholder' | translate"
          />
        </gl-field>

        <gl-field
          [label]="quantityLabel()"
          [required]="true"
          [hint]="quantityHint()"
          controlId="item-order-quantity"
        >
          <p-inputnumber
            inputId="item-order-quantity"
            formControlName="quantity"
            [min]="1"
            [showButtons]="false"
            fluid
            [placeholder]="'item360.order.quantityPlaceholder' | translate"
          />
        </gl-field>

        <gl-field [label]="'item360.order.unitCost' | translate" [hint]="'item360.order.unitCostHint' | translate" controlId="item-order-unit-cost">
          <p-inputnumber
            inputId="item-order-unit-cost"
            formControlName="unitCost"
            [min]="0"
            [maxFractionDigits]="4"
            [showButtons]="false"
            fluid
            [placeholder]="'item360.order.unitCostPlaceholder' | translate"
          />
        </gl-field>

        @if (cartonsAvailable()) {
          <label class="inventory-checkbox" for="item-order-cartons">
            <p-checkbox inputId="item-order-cartons" formControlName="inCartons" [binary]="true" />
            {{ 'item360.order.inCartons' | translate: { units: item()?.unitsPerCarton ?? 0 } }}
          </label>
        }
      </div>
    </his-inventory-form-dialog>
  `,
})
export class ItemOrderDialogComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  readonly visible = model(false);
  readonly item = input<OrderItemTarget | null>(null);
  readonly suppliers = input<OrderSupplierOption[]>([]);
  readonly warehouses = input<{ label: string; value: string }[]>([]);

  /** The warehouse to start on -- the one this item already has available stock in. */
  readonly defaultWarehouseId = input<string | null>(null);

  /** Lets the host re-read the item once an order lands, so its open-documents figure is right. */
  readonly ordered = output<void>();

  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    supplierId: ['', [Validators.required]],
    warehouseId: ['', [Validators.required]],
    quantity: this.formBuilder.control<number | null>(null, [Validators.required, Validators.min(1)]),
    unitCost: this.formBuilder.control<number | null>(null, [Validators.min(0)]),
    inCartons: [false],
  });

  protected readonly cartonsAvailable = computed<boolean>(() => (this.item()?.unitsPerCarton ?? 0) > 0);

  protected readonly quantityLabel = computed<string>(() =>
    this.translate.instant(this.form.controls.inCartons.value ? 'item360.order.quantityCartons' : 'common.quantity'),
  );

  protected readonly quantityHint = computed<string | null>(() => {
    const perCarton = this.item()?.unitsPerCarton ?? 0;
    return this.form.controls.inCartons.value && perCarton > 0
      ? this.translate.instant('item360.order.quantityCartonsHint', { units: perCarton })
      : null;
  });

  constructor() {
    // Opening with the warehouse already chosen is the whole point of acting in place: the common
    // case is "more of this, where it already lives".
    effect(() => {
      if (this.visible()) {
        this.form.controls.warehouseId.setValue(this.defaultWarehouseId() ?? '');
        if (this.suppliers().length === 1) {
          this.form.controls.supplierId.setValue(this.suppliers()[0].value);
        }
      }
    });

    // An item with no carton size cannot be ordered in cartons, and the checkbox is not rendered --
    // so a stale `true` left over from a previous item would silently send the wrong field.
    effect(() => {
      if (!this.cartonsAvailable()) {
        this.form.controls.inCartons.setValue(false);
      }
    });
  }

  protected reset(): void {
    this.form.reset({ inCartons: false });
    this.error.set(null);
    this.saving.set(false);
  }

  protected submit(): void {
    const item = this.item();
    if (this.form.invalid || !item) {
      return;
    }

    const value = this.form.getRawValue();
    const quantity = value.quantity ?? 0;
    this.saving.set(true);
    this.error.set(null);

    this.purchaseOrderService
      .create(
        {
          supplierId: value.supplierId,
          warehouseId: value.warehouseId,
          lines: [
            {
              itemId: item.id,
              // Exactly one of these, never both: the command's own rule.
              orderedQuantity: value.inCartons ? null : quantity,
              orderedQuantityInCartons: value.inCartons ? quantity : null,
              bonusQuantity: null,
              unitCost: value.unitCost,
            },
          ],
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('item360.order.created'));
          this.reset();
          this.visible.set(false);
          this.ordered.emit();
        },
        error: (err: { message?: string }) => {
          this.error.set(err?.message || this.translate.instant('item360.order.failed'));
          this.saving.set(false);
        },
      });
  }
}
