import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AbstractControl, FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {LanguageService, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { forkJoin, of } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryFormPageComponent } from '../shared/inventory-form-page.component';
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
    ReactiveFormsModule,
    RouterLink,
    InventoryPageComponent,
    InventoryFormPageComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page bare>
      <his-inventory-form-page
        [title]="formTitle()"
        [subtitle]="formSubtitle()"
        [backLink]="backLink()"
        [backLabel]="backLabel()"
        [submitLabel]="submitLabel()"
        [saving]="saving()"
        [submitDisabled]="form.invalid"
        [error]="saveError()"
        (submitted)="save()"
        (cancelled)="cancel()"
      >
          @if (prefilledFromShortage()) {
            <p-message severity="info" [closable]="false" styleClass="purchase-order-form__prefill-notice">
              {{ 'purchaseOrders.form.prefillNotice' | translate }}
            </p-message>
          }

          <!-- An order that has left Draft cannot be edited, so the warning replaces the form
               rather than sitting above it. -->
          @if (loadedNonDraft()) {
            <p-message severity="warn" [closable]="false" styleClass="purchase-order-form__prefill-notice">
              {{ 'purchaseOrders.form.nonDraftNotice' | translate }}
            </p-message>
          } @else {
            <form [formGroup]="form" (ngSubmit)="save()" class="purchase-order-form__form">
              <h2 class="inventory-section-title">{{ 'purchaseOrders.form.sectionOrderDetails' | translate }}</h2>
              <p class="purchase-order-form__section-hint">{{ 'purchaseOrders.form.orderDetailsHint' | translate }}</p>

              <div class="purchase-order-form__row">
                <label class="inventory-field" for="po-form-supplier">
                  {{ 'common.supplier' | translate }}
                  <p-select
                    inputId="po-form-supplier"
                    formControlName="supplierId"
                    [options]="suppliers()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'purchaseOrders.form.supplierPlaceholder' | translate"
                  >
                    <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
                    <ng-template #item let-option>{{ localizedName(option) }}</ng-template>
                  </p-select>
                  @if (isInvalid(form.controls.supplierId)) {
                    <small class="purchase-order-form__field-error">{{ 'purchaseOrders.form.supplierRequired' | translate }}</small>
                  }
                </label>

                <label class="inventory-field" for="po-form-warehouse">
                  {{ 'common.warehouse' | translate }}
                  <p-select
                    inputId="po-form-warehouse"
                    formControlName="warehouseId"
                    [options]="warehouses()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'cycleCounts.form.warehousePlaceholder' | translate"
                  >
                    <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
                    <ng-template #item let-option>{{ localizedName(option) }}</ng-template>
                  </p-select>
                  @if (isInvalid(form.controls.warehouseId)) {
                    <small class="purchase-order-form__field-error">{{ 'purchaseOrders.form.warehouseRequired' | translate }}</small>
                  }
                </label>
              </div>

              <h2 class="inventory-section-title">{{ 'warehouseTransfers.form.sectionLines' | translate }}</h2>
              <p class="purchase-order-form__section-hint">{{ 'purchaseOrders.form.linesHint' | translate }}</p>

              <div formArrayName="lines" class="purchase-order-form__lines">
                @for (line of lines.controls; track $index; let i = $index) {
                  <div [formGroupName]="i" class="purchase-order-form__line">
                    <label class="inventory-field" [attr.for]="'po-form-line-item-' + i">
                      {{ 'common.item' | translate }}
                      <p-select
                        [inputId]="'po-form-line-item-' + i"
                        formControlName="itemId"
                        [options]="items()"
                        optionLabel="code"
                        optionValue="id"
                        [placeholder]="'warehouseTransfers.form.selectItemPlaceholder' | translate"
                      >
                        <ng-template #selectedItem let-selected>
                          {{ itemLabel(selected) }}
                        </ng-template>
                        <ng-template #item let-option>
                          {{ itemLabel(option) }}
                        </ng-template>
                      </p-select>
                      @if (isInvalid(line.get('itemId'))) {
                        <small class="purchase-order-form__field-error">{{ 'purchaseOrders.form.itemRequired' | translate }}</small>
                      }
                    </label>

                    <label class="inventory-checkbox" [attr.for]="'po-form-line-cartons-' + i">
                      <p-checkbox [inputId]="'po-form-line-cartons-' + i" formControlName="enterInCartons" [binary]="true" />
                      {{ 'purchaseOrders.form.enterByCarton' | translate }}
                    </label>

                    @if (line.value.enterInCartons) {
                      <label class="inventory-field" [attr.for]="'po-form-line-qty-ctn-' + i">
                        {{ 'purchaseOrders.form.quantityCartons' | translate }}
                        <input
                          [id]="'po-form-line-qty-ctn-' + i"
                          pInputText
                          type="number"
                          formControlName="orderedQuantityInCartons"
                        />
                        @if (isInvalid(line.get('orderedQuantityInCartons'))) {
                          <small class="purchase-order-form__field-error">{{ 'purchaseOrders.form.quantityGreaterThanZero' | translate }}</small>
                        }
                      </label>
                      @if (!itemHasCartonFactor(i)) {
                        <span class="purchase-order-form__error">{{ 'purchaseOrders.form.noCartonFactor' | translate }}</span>
                      }
                    } @else {
                      <label class="inventory-field" [attr.for]="'po-form-line-qty-' + i">
                        {{ 'common.quantity' | translate }}
                        <input [id]="'po-form-line-qty-' + i" pInputText type="number" formControlName="orderedQuantity" />
                        @if (isInvalid(line.get('orderedQuantity'))) {
                          <small class="purchase-order-form__field-error">{{ 'purchaseOrders.form.quantityGreaterThanZero' | translate }}</small>
                        }
                      </label>
                    }

                    <label class="inventory-field" [attr.for]="'po-form-line-bonus-' + i">
                      {{ 'purchaseOrders.form.bonusQuantity' | translate }}
                      <input
                        [id]="'po-form-line-bonus-' + i"
                        pInputText
                        type="number"
                        min="0"
                        formControlName="bonusQuantity"
                        [placeholder]="'purchaseOrders.form.bonusQuantityPlaceholder' | translate"
                      />
                      @if (isInvalid(line.get('bonusQuantity'))) {
                        <small class="purchase-order-form__field-error">{{ 'purchaseOrders.form.bonusQuantityNonNegative' | translate }}</small>
                      }
                    </label>

                    @if (canWrite()) {
                      <p-button
                        severity="secondary"
                        [text]="true"
                        icon="pi pi-trash"
                        [label]="'warehouseTransfers.form.remove' | translate"
                        (onClick)="removeLine(i)"
                      />
                    }
                  </div>
                }
              </div>

              @if (canWrite()) {
                <p-button severity="secondary" [outlined]="true" icon="pi pi-plus" [label]="'warehouseTransfers.form.addLine' | translate" (onClick)="addLine()" />
              }

          </form>
        }
      </his-inventory-form-page>
    </his-inventory-page>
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
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);

  /** Picks the Arabic name in Arabic mode, falling back to the English name. */
  protected localizedName(entity: { name: string; arabicName?: string | null }): string {
    return this.languageService.language() === 'ar' && entity.arabicName ? entity.arabicName : entity.name;
  }
  protected readonly permissionService = inject(PermissionService);

  protected readonly canWrite = (): boolean =>
    this.isEditMode()
      ? this.permissionService.hasPermission('inventory:purchase-orders:update')
      : this.permissionService.hasPermission('inventory:purchase-orders:write');

  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly saving = signal(false);

  /** A failed save, shown in the footer beside the button that caused it rather than as a toast. */
  protected readonly saveError = signal<string | null>(null);

  /**
   * The head reads differently for a new order and an edit, so the strings are computed rather than
   * branched in the template -- the frame takes plain strings, and a template that decides its own
   * title twice over is how the two halves drift apart.
   */
  protected readonly formTitle = computed(() =>
    this.translate.instant(this.isEditMode() ? 'purchaseOrders.form.titleEdit' : 'purchaseOrders.form.titleNew'),
  );

  protected readonly formSubtitle = computed(() =>
    this.translate.instant(this.isEditMode() ? 'purchaseOrders.form.subtitleEdit' : 'purchaseOrders.form.subtitleNew'),
  );

  protected readonly backLink = computed(() =>
    this.isEditMode() ? `/purchase-orders/${this.editingId()}` : '/purchase-orders',
  );

  protected readonly backLabel = computed(() =>
    this.translate.instant(this.isEditMode() ? 'purchaseOrders.form.backToOrder' : 'purchaseOrders.form.backToOrders'),
  );

  protected readonly submitLabel = computed(() =>
    this.translate.instant(this.isEditMode() ? 'suppliers.list.saveChanges' : 'purchaseOrders.form.create'),
  );
  protected readonly prefilledFromShortage = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly loadedNonDraft = signal(false);

  /** Line ids present when the order was loaded, keyed by form-array index, for diffing on save. */
  private originalLineIds: (string | null)[] = [];

  protected readonly isEditMode = () => this.editingId() !== null;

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

    const editId = this.route.snapshot.paramMap.get('id');

    if (editId) {
      this.editingId.set(editId);
      this.loadForEdit(editId);
    } else {
      this.applyReorderPrefill();
    }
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

  private loadForEdit(id: string): void {
    this.purchaseOrderService.getById(id).subscribe({
      next: (order) => {
        if (order.status !== 'Draft') {
          this.loadedNonDraft.set(true);
          return;
        }

        this.form.patchValue({
          supplierId: order.supplierId,
          warehouseId: order.warehouseId,
        });

        this.lines.clear();
        this.originalLineIds = [];

        for (const line of order.lines) {
          this.lines.push(
            this.createLineGroup({
              itemId: line.itemId,
              enterInCartons: false,
              orderedQuantity: line.orderedQuantity,
              orderedQuantityInCartons: null,
              bonusQuantity: line.bonusQuantity,
            }),
          );
          this.originalLineIds.push(line.id);
        }

        if (this.lines.length === 0) {
          this.lines.push(this.createLineGroup());
          this.originalLineIds.push(null);
        }
      },
      error: () => this.toastService.error(this.translate.instant('purchaseOrders.form.loadError')),
    });
  }

  protected isInvalid(control: AbstractControl | null): boolean {
    return !!control && control.invalid && (control.dirty || control.touched);
  }

  protected itemLabel(item: Item | undefined): string {
    return item ? `${item.code} — ${this.localizedName(item)}` : '';
  }

  protected itemHasCartonFactor(index: number): boolean {
    const itemId = this.lines.at(index).value.itemId as string | null;
    const item = itemId ? this.items().find((i) => i.id === itemId) : undefined;
    return !!item?.unitsPerCarton;
  }

  protected addLine(): void {
    this.lines.push(this.createLineGroup());
    this.originalLineIds.push(null);
  }

  protected removeLine(index: number): void {
    if (this.lines.length > 1) {
      this.lines.removeAt(index);
      this.originalLineIds.splice(index, 1);
    }
  }

  protected cancel(): void {
    if (this.isEditMode()) {
      this.router.navigate(['/purchase-orders', this.editingId()]);
    } else {
      this.router.navigate(['/purchase-orders']);
    }
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    if (this.isEditMode()) {
      this.saveEdit();
    } else {
      this.saveCreate();
    }
  }

  private saveCreate(): void {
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
          this.toastService.success(this.translate.instant('purchaseOrders.form.createdToast'));
          this.router.navigate(['/purchase-orders', created.id]);
        },
        error: () => {
          this.saveError.set(this.translate.instant('purchaseOrders.form.createError'));
          this.saving.set(false);
        },
      });
  }

  private saveEdit(): void {
    const value = this.form.getRawValue();
    const id = this.editingId();

    if (value.supplierId === null || value.warehouseId === null || id === null) {
      return;
    }

    this.saving.set(true);

    const currentLines = value.lines.filter((line) => line.itemId !== null);
    const removedLineIds = this.originalLineIds.filter(
      (lineId, index): lineId is string => lineId !== null && index >= currentLines.length,
    );

    const lineOperations = currentLines.map((line, index) => {
      const lineInput = {
        itemId: line.itemId as string,
        orderedQuantity: line.enterInCartons ? null : line.orderedQuantity,
        orderedQuantityInCartons: line.enterInCartons ? line.orderedQuantityInCartons : null,
        bonusQuantity: line.bonusQuantity || null,
      };

      const originalLineId = this.originalLineIds[index];

      return originalLineId
        ? this.purchaseOrderService.updateLine({ purchaseOrderId: id, lineId: originalLineId, ...lineInput })
        : this.purchaseOrderService.addLine({ purchaseOrderId: id, ...lineInput });
    });

    const removeOperations = removedLineIds.map((lineId) => this.purchaseOrderService.removeLine(id, lineId));

    forkJoin([
      this.purchaseOrderService.update({ id, supplierId: value.supplierId, warehouseId: value.warehouseId }),
      ...lineOperations,
      ...removeOperations,
      of(null),
    ]).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('purchaseOrders.form.updatedToast'));
        this.router.navigate(['/purchase-orders', id]);
      },
      error: () => {
        this.saveError.set(this.translate.instant('purchaseOrders.form.updateError'));
        this.saving.set(false);
      },
    });
  }

  private createLineGroup(initial?: {
    itemId: string | null;
    enterInCartons: boolean;
    orderedQuantity: number | null;
    orderedQuantityInCartons: number | null;
    bonusQuantity: number | null;
  }) {
    return this.formBuilder.nonNullable.group({
      itemId: [initial?.itemId ?? (null as string | null), Validators.required],
      enterInCartons: [initial?.enterInCartons ?? false],
      orderedQuantity: [initial?.orderedQuantity ?? (1 as number | null), [Validators.min(0.0001)]],
      orderedQuantityInCartons: [initial?.orderedQuantityInCartons ?? (null as number | null), [Validators.min(0.0001)]],
      bonusQuantity: [initial?.bonusQuantity ?? (null as number | null), [Validators.min(0)]],
    });
  }
}
