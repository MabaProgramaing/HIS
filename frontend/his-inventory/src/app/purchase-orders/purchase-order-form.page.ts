import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Supplier } from '../suppliers/supplier.models';
import { SupplierService } from '../suppliers/supplier.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { PurchaseOrderService } from './purchase-order.service';

@Component({
  selector: 'his-inventory-purchase-order-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ReactiveFormsModule,
    RouterLink,
    InventoryNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    MessageModule,
    SelectModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="purchase-order-form">
        <header class="purchase-order-form__header">
          <p-button
            severity="secondary"
            [text]="true"
            icon="pi pi-arrow-left"
            label="Back to Purchase Orders"
            routerLink="/purchase-orders"
          />
          <h1>New Purchase Order</h1>
          <p class="purchase-order-form__subtitle">Create a draft order and add lines before submitting it for approval.</p>
        </header>

        @if (prefilledFromShortage()) {
          <p-message severity="info" [closable]="false" styleClass="purchase-order-form__prefill-notice">
            Pre-filled from the Warehouse Shortages report -- supplier and item/quantity below are the
            suggested reorder. Review before submitting.
          </p-message>
        }

        <p-card>
          <form [formGroup]="form" (ngSubmit)="save()" class="purchase-order-form__form">
            <div class="purchase-order-form__section-title">Order Details</div>
            <p class="purchase-order-form__section-hint">Choose the supplier to order from and the warehouse to receive into.</p>

            <div class="purchase-order-form__row">
              <label class="purchase-order-form__field" for="po-form-supplier">
                Supplier
                <p-select
                  inputId="po-form-supplier"
                  formControlName="supplierId"
                  [options]="suppliers()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select supplier..."
                />
              </label>

              <label class="purchase-order-form__field" for="po-form-warehouse">
                Warehouse
                <p-select
                  inputId="po-form-warehouse"
                  formControlName="warehouseId"
                  [options]="warehouses()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select warehouse..."
                />
              </label>
            </div>

            <div class="purchase-order-form__section-title">Lines</div>
            <p class="purchase-order-form__section-hint">Add at least one item and the quantity to order.</p>

            <div formArrayName="lines" class="purchase-order-form__lines">
              @for (line of lines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="purchase-order-form__line">
                  <label class="purchase-order-form__field" [attr.for]="'po-form-line-item-' + i">
                    Item
                    <p-select
                      [inputId]="'po-form-line-item-' + i"
                      formControlName="itemId"
                      [options]="items()"
                      optionLabel="code"
                      optionValue="id"
                      placeholder="Select item..."
                    >
                      <ng-template #selectedItem let-selected>
                        {{ itemLabel(selected) }}
                      </ng-template>
                      <ng-template #item let-option>
                        {{ itemLabel(option) }}
                      </ng-template>
                    </p-select>
                  </label>

                  <label class="purchase-order-form__checkbox" [attr.for]="'po-form-line-cartons-' + i">
                    <p-checkbox [inputId]="'po-form-line-cartons-' + i" formControlName="enterInCartons" [binary]="true" />
                    Enter by carton
                  </label>

                  @if (line.value.enterInCartons) {
                    <label class="purchase-order-form__field" [attr.for]="'po-form-line-qty-ctn-' + i">
                      Quantity (cartons)
                      <input
                        [id]="'po-form-line-qty-ctn-' + i"
                        pInputText
                        type="number"
                        formControlName="orderedQuantityInCartons"
                      />
                    </label>
                    @if (!itemHasCartonFactor(i)) {
                      <span class="purchase-order-form__error">This item has no units-per-carton conversion factor.</span>
                    }
                  } @else {
                    <label class="purchase-order-form__field" [attr.for]="'po-form-line-qty-' + i">
                      Quantity
                      <input [id]="'po-form-line-qty-' + i" pInputText type="number" formControlName="orderedQuantity" />
                    </label>
                  }

                  <label class="purchase-order-form__field" [attr.for]="'po-form-line-bonus-' + i">
                    Bonus Quantity
                    <input
                      [id]="'po-form-line-bonus-' + i"
                      pInputText
                      type="number"
                      min="0"
                      formControlName="bonusQuantity"
                      placeholder="Optional free stock"
                    />
                  </label>

                  <p-button
                    severity="secondary"
                    [text]="true"
                    icon="pi pi-trash"
                    label="Remove"
                    (onClick)="removeLine(i)"
                  />
                </div>
              }
            </div>

            <p-button severity="secondary" [outlined]="true" icon="pi pi-plus" label="Add Line" (onClick)="addLine()" />

            <div class="purchase-order-form__actions">
              <p-button severity="secondary" [text]="true" label="Cancel" (onClick)="cancel()" />
              <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" label="Create" />
            </div>
          </form>
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './purchase-order-form.page.scss',
})
export class PurchaseOrderFormPage {
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly supplierService = inject(SupplierService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly saving = signal(false);
  protected readonly prefilledFromShortage = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    supplierId: [null as string | null, Validators.required],
    warehouseId: [null as string | null, Validators.required],
    lines: this.formBuilder.array([this.createLineGroup()]),
  });

  protected get lines(): FormArray {
    return this.form.controls.lines;
  }

  constructor() {
    this.supplierService.list().subscribe((suppliers) => this.suppliers.set(suppliers));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set(warehouses));
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.applyReorderPrefill();
  }

  /**
   * Deep-link pre-fill from the Warehouse Shortages report's "Reorder" quick action --
   * supplierId/warehouseId/itemId/quantity query params seed the form so the user doesn't have to
   * re-look-up the suggested supplier and re-type the shortage quantity.
   */
  private applyReorderPrefill(): void {
    const params = this.route.snapshot.queryParamMap;
    const supplierId = params.get('supplierId');
    const warehouseId = params.get('warehouseId');
    const itemId = params.get('itemId');
    const quantity = params.get('quantity');

    if (!supplierId && !warehouseId && !itemId) {
      return;
    }

    this.prefilledFromShortage.set(true);

    this.form.patchValue({
      supplierId: supplierId ?? null,
      warehouseId: warehouseId ?? null,
    });

    if (itemId) {
      this.lines.at(0).patchValue({
        itemId,
        orderedQuantity: quantity ? Number(quantity) : 1,
      });
    }
  }

  protected itemLabel(item: Item | undefined): string {
    return item ? `${item.code} — ${item.name}` : '';
  }

  protected itemHasCartonFactor(index: number): boolean {
    const itemId = this.lines.at(index).value.itemId as string | null;
    const item = itemId ? this.items().find((i) => i.id === itemId) : undefined;
    return !!item?.unitsPerCarton;
  }

  protected addLine(): void {
    this.lines.push(this.createLineGroup());
  }

  protected removeLine(index: number): void {
    if (this.lines.length > 1) {
      this.lines.removeAt(index);
    }
  }

  protected cancel(): void {
    this.router.navigate(['/purchase-orders']);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.supplierId === null || value.warehouseId === null) {
      return;
    }

    this.saving.set(true);

    this.purchaseOrderService
      .create(
        {
          supplierId: value.supplierId,
          warehouseId: value.warehouseId,
          lines: value.lines
            .filter((line) => line.itemId !== null)
            .map((line) => ({
              itemId: line.itemId as string,
              orderedQuantity: line.enterInCartons ? null : line.orderedQuantity,
              orderedQuantityInCartons: line.enterInCartons ? line.orderedQuantityInCartons : null,
              bonusQuantity: line.bonusQuantity || null,
            })),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (created) => {
          this.toastService.success('Purchase order created.');
          this.router.navigate(['/purchase-orders', created.id]);
        },
        error: () => {
          this.toastService.error('Failed to create purchase order.');
          this.saving.set(false);
        },
      });
  }

  private createLineGroup() {
    return this.formBuilder.nonNullable.group({
      itemId: [null as string | null, Validators.required],
      enterInCartons: [false],
      orderedQuantity: [1 as number | null, [Validators.min(0.0001)]],
      orderedQuantityInCartons: [null as number | null, [Validators.min(0.0001)]],
      bonusQuantity: [null as number | null, [Validators.min(0)]],
    });
  }
}
