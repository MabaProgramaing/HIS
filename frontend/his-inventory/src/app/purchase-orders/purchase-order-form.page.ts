import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, InventoryNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="purchase-order-form">
        <h1>New Purchase Order</h1>

        <form [formGroup]="form" (ngSubmit)="save()">
          <label class="purchase-order-form__field" for="purchase-order-supplier">
            Supplier
            <p-select
              inputId="purchase-order-supplier"
              formControlName="supplierId"
              [options]="suppliers()"
              optionLabel="name"
              optionValue="id"
              placeholder="Select supplier..."
              fluid
            />
          </label>

          <label class="purchase-order-form__field" for="purchase-order-warehouse">
            Warehouse
            <p-select
              inputId="purchase-order-warehouse"
              formControlName="warehouseId"
              [options]="warehouses()"
              optionLabel="name"
              optionValue="id"
              placeholder="Select warehouse..."
              fluid
            />
          </label>

          <h2>Lines</h2>

          <div formArrayName="lines">
            @for (line of lines.controls; track $index; let i = $index) {
              <div [formGroupName]="i" class="purchase-order-form__line">
                <label class="purchase-order-form__field" for="purchase-order-line-item-{{ i }}">
                  Item
                  <p-select
                    inputId="purchase-order-line-item-{{ i }}"
                    formControlName="itemId"
                    [options]="itemOptions()"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="Select item..."
                    [filter]="true"
                    fluid
                  />
                </label>

                <gl-input label="Quantity" type="number" formControlName="orderedQuantity" />

                <gl-button variant="ghost" (pressed)="removeLine(i)">Remove</gl-button>
              </div>
            }
          </div>

          <gl-button variant="secondary" (pressed)="addLine()">Add Line</gl-button>

          <div class="purchase-order-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Create</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
})
export class PurchaseOrderFormPage {
  private readonly purchaseOrderService = inject(PurchaseOrderService);
  private readonly supplierService = inject(SupplierService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ label: `${item.code} — ${item.name}`, value: item.id })),
  );
  protected readonly saving = signal(false);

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
            .map((line) => ({ itemId: line.itemId as string, orderedQuantity: line.orderedQuantity })),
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
      orderedQuantity: [1, [Validators.required, Validators.min(0.0001)]],
    });
  }
}
