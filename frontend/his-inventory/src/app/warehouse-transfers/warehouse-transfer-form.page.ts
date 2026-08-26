import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { WarehouseTransferService } from './warehouse-transfer.service';

@Component({
  selector: 'his-inventory-warehouse-transfer-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ReactiveFormsModule,
    RouterLink,
    InventoryNavComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="warehouse-transfer-form">
        <header class="warehouse-transfer-form__header">
          <p-button
            severity="secondary"
            [text]="true"
            icon="pi pi-arrow-left"
            label="Back to Warehouse Transfers"
            routerLink="/warehouse-transfers"
          />
          <h1>New Warehouse Transfer</h1>
          <p class="warehouse-transfer-form__subtitle">
            Move stock from one warehouse to another. Transfers post immediately -- there is no draft or approval step.
          </p>
        </header>

        <p-card>
          <form [formGroup]="form" (ngSubmit)="save()" class="warehouse-transfer-form__form">
            <div class="warehouse-transfer-form__section-title">Transfer Details</div>
            <p class="warehouse-transfer-form__section-hint">Choose the warehouse stock is leaving and the warehouse it's going to.</p>

            <div class="warehouse-transfer-form__row">
              <label class="warehouse-transfer-form__field" for="xfr-form-source">
                Source Warehouse
                <p-select
                  inputId="xfr-form-source"
                  formControlName="sourceWarehouseId"
                  [options]="warehouses()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select source warehouse..."
                >
                  <ng-template #item let-option>
                    <span class="warehouse-transfer-form__option">
                      {{ option.name }}
                      @if (isDepartment(option)) {
                        <p-tag severity="success" value="Department" />
                      }
                    </span>
                  </ng-template>
                </p-select>
              </label>

              <label class="warehouse-transfer-form__field" for="xfr-form-destination">
                Destination Warehouse
                <p-select
                  inputId="xfr-form-destination"
                  formControlName="destinationWarehouseId"
                  [options]="warehouses()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select destination warehouse..."
                >
                  <ng-template #item let-option>
                    <span class="warehouse-transfer-form__option">
                      {{ option.name }}
                      @if (isDepartment(option)) {
                        <p-tag severity="success" value="Department" />
                      }
                    </span>
                  </ng-template>
                </p-select>
              </label>

              <label class="warehouse-transfer-form__field" for="xfr-form-reference">
                Reference Number
                <input
                  id="xfr-form-reference"
                  pInputText
                  formControlName="referenceNumber"
                  placeholder="Requisition slip or external reference..."
                />
                <p class="warehouse-transfer-form__field-hint">
                  Optional external reference only. The transfer number is generated automatically.
                </p>
              </label>
            </div>

            @if (sameWarehouseError()) {
              <p class="warehouse-transfer-form__error">Source and destination warehouses must be different.</p>
            }

            <div class="warehouse-transfer-form__section-title">Lines</div>
            <p class="warehouse-transfer-form__section-hint">Add at least one item and the quantity to transfer.</p>

            <div formArrayName="lines" class="warehouse-transfer-form__lines">
              @for (line of lines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="warehouse-transfer-form__line">
                  <label class="warehouse-transfer-form__field" [attr.for]="'xfr-form-line-item-' + i">
                    Item
                    <p-select
                      [inputId]="'xfr-form-line-item-' + i"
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

                  <label class="warehouse-transfer-form__field" [attr.for]="'xfr-form-line-qty-' + i">
                    Quantity
                    <input [id]="'xfr-form-line-qty-' + i" pInputText type="number" formControlName="quantity" />
                  </label>

                  @if (permissionService.hasPermission('inventory:transfers:write')) {
                    <p-button
                      severity="secondary"
                      [text]="true"
                      icon="pi pi-trash"
                      label="Remove"
                      (onClick)="removeLine(i)"
                    />
                  }
                </div>
              }
            </div>

            @if (permissionService.hasPermission('inventory:transfers:write')) {
              <p-button severity="secondary" [outlined]="true" icon="pi pi-plus" label="Add Line" (onClick)="addLine()" />
            }

            <div class="warehouse-transfer-form__actions">
              <p-button severity="secondary" [text]="true" label="Cancel" (onClick)="cancel()" />
              @if (permissionService.hasPermission('inventory:transfers:write')) {
                <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" label="Post Transfer" />
              }
            </div>
          </form>
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './warehouse-transfer-form.page.scss',
})
export class WarehouseTransferFormPage {
  private readonly warehouseTransferService = inject(WarehouseTransferService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly saving = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    sourceWarehouseId: [null as string | null, Validators.required],
    destinationWarehouseId: [null as string | null, Validators.required],
    referenceNumber: [''],
    lines: this.formBuilder.array([this.createLineGroup()]),
  });

  protected get lines(): FormArray {
    return this.form.controls.lines;
  }

  constructor() {
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set(warehouses));
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
  }

  protected itemLabel(item: Item | undefined): string {
    return item ? `${item.code} — ${item.name}` : '';
  }

  protected isDepartment(warehouse: Warehouse | undefined): boolean {
    return warehouse?.type === 'DepartmentalStore';
  }

  protected sameWarehouseError(): boolean {
    const { sourceWarehouseId, destinationWarehouseId } = this.form.getRawValue();
    return !!sourceWarehouseId && !!destinationWarehouseId && sourceWarehouseId === destinationWarehouseId;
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
    this.router.navigate(['/warehouse-transfers']);
  }

  protected save(): void {
    if (this.form.invalid || this.sameWarehouseError()) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.sourceWarehouseId === null || value.destinationWarehouseId === null) {
      return;
    }

    this.saving.set(true);

    this.warehouseTransferService
      .create(
        {
          sourceWarehouseId: value.sourceWarehouseId,
          destinationWarehouseId: value.destinationWarehouseId,
          referenceNumber: value.referenceNumber || null,
          lines: value.lines
            .filter((line) => line.itemId !== null)
            .map((line) => ({ itemId: line.itemId as string, quantity: line.quantity })),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (created) => {
          this.toastService.success('Warehouse transfer posted.');
          this.router.navigate(['/warehouse-transfers', created.id]);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? 'Failed to post warehouse transfer.');
          this.saving.set(false);
        },
      });
  }

  private createLineGroup() {
    return this.formBuilder.nonNullable.group({
      itemId: [null as string | null, Validators.required],
      quantity: [1, [Validators.required, Validators.min(0.0001)]],
    });
  }
}
