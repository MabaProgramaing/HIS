import { DatePipe, DecimalPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ConfirmDialogService, LanguageService, PermissionService, ToastService, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import {
  REPLENISHMENT_METHODS,
  ReplenishmentMethod,
  StockParLevel,
} from '../../replenishment/replenishment.models';
import { ReplenishmentService } from '../../replenishment/replenishment.service';
import {
  SupplierItem,
  toUpdateSupplierItemRequest,
} from '../../suppliers/supplier-item.models';
import { SupplierService } from '../../suppliers/supplier.service';
import { Warehouse } from '../../warehouses/warehouse.models';
import { WarehouseService } from '../../warehouses/warehouse.service';
import { InventoryDrawerComponent } from '../../shared/inventory-drawer.component';
import { InventoryEditSectionComponent, withSectionChanges } from '../../shared/inventory-edit-section.component';
import { InventoryInlineEditComponent } from '../../shared/inventory-inline-edit.component';
import {
  Item,
  Item360Supplier,
  ItemUnitConversion,
  UNIT_CONVERSION_TYPES,
  UnitOfMeasure,
  toUpdateItemRequest,
} from '../item.models';
import { ItemService } from '../item.service';

/**
 * How this item is bought: the quantity that triggers a reorder, the pack it arrives in, the units
 * it converts between, and who sells it.
 *
 * These lived in three places. The reorder point and carton size were sections of the 698-line
 * `/items/:id` form; the unit conversions were further down the same form and reachable nowhere
 * else; the supplier terms were a read-only table on the 360 view with a link out to
 * `/suppliers/:id/catalog`. Buying one item meant three destinations and, for the form, one Save
 * that submitted all nine sections.
 *
 * The item's own fields save a section at a time through the existing whole-object `PUT`. The
 * conversions are their own endpoints and keep their own permission, so the panel is absent rather
 * than broken for someone who may not read them.
 */
@Component({
  selector: 'his-inventory-item-purchasing-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    DatePipe,
    DecimalPipe,
    RouterLink,
    ReactiveFormsModule,
    ButtonModule,
    CheckboxModule,
    InputNumberModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
    InventoryDrawerComponent,
    InventoryEditSectionComponent,
    InventoryInlineEditComponent,
  ],
  template: `
    <div class="item-purchasing-tab">
      <his-inventory-edit-section
        [title]="'items.form.sectionReorderPoint' | translate"
        [form]="reorder"
        permission="inventory:items:write"
        [saving]="savingReorder()"
        [error]="reorderError()"
        (save)="saveReorder()"
        #reorderSection
      >
        <p class="item-purchasing-tab__hint">{{ 'items.form.reorderPointHint' | translate }}</p>

        <div [formGroup]="reorder" class="item-purchasing-tab__fields">
          <his-inventory-inline-edit
            [label]="'items.form.minQuantityLabel' | translate"
            [display]="quantityLabel(itemRecord().minQuantity)"
            controlId="purchasing-min-quantity"
          >
            <p-inputnumber
              editor
              inputId="purchasing-min-quantity"
              formControlName="minQuantity"
              [min]="0"
              [showButtons]="false"
              styleClass="item-purchasing-tab__control"
              [placeholder]="'items.form.minQuantityPlaceholder' | translate"
            />
          </his-inventory-inline-edit>

          <his-inventory-inline-edit
            [label]="'items.form.unitsPerCartonLabel' | translate"
            [display]="quantityLabel(itemRecord().unitsPerCarton)"
            controlId="purchasing-units-per-carton"
          >
            <p-inputnumber
              editor
              inputId="purchasing-units-per-carton"
              formControlName="unitsPerCarton"
              [min]="0"
              [maxFractionDigits]="2"
              [showButtons]="false"
              styleClass="item-purchasing-tab__control"
              [placeholder]="'items.form.unitsPerCartonPlaceholder' | translate"
            />
          </his-inventory-inline-edit>
        </div>

        <p class="item-purchasing-tab__hint">{{ 'items.form.cartonPackagingHint' | translate }}</p>
      </his-inventory-edit-section>

      @if (canReadConversions()) {
        <section class="item-purchasing-tab__panel" aria-labelledby="purchasing-conversions">
          <h2 class="inventory-section-title" id="purchasing-conversions">
            {{ 'items.form.sectionUnitConversions' | translate }}
          </h2>
          <p class="item-purchasing-tab__hint">{{ 'items.form.unitConversionsHint' | translate }}</p>

          <p-table [value]="conversions()" dataKey="id" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'itemUnitConversions.from' | translate }}</th>
                <th>{{ 'itemUnitConversions.to' | translate }}</th>
                <th class="item-purchasing-tab__num">{{ 'itemUnitConversions.factor' | translate }}</th>
                <th>{{ 'itemUnitConversions.type' | translate }}</th>
                <th>{{ 'itemUnitConversions.effectiveDate' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-conversion>
              <tr>
                <td>{{ conversion.fromUomCode }}</td>
                <td>{{ conversion.toUomCode }}</td>
                <td class="item-purchasing-tab__num">{{ conversion.factor | number: '1.0-6' }}</td>
                <td>{{ 'unitConversionType.' + conversion.conversionType | translate }}</td>
                <td>{{ conversion.effectiveDate | date: 'yyyy-MM-dd' }}</td>
                <td>
                  @if (canWriteConversions()) {
                    <p-button
                      size="small"
                      severity="danger"
                      [text]="true"
                      icon="pi pi-trash"
                      [ariaLabel]="'common.remove' | translate"
                      (onClick)="removeConversion(conversion)"
                    />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6" class="item-purchasing-tab__muted">
                  {{ 'itemUnitConversions.empty' | translate }}
                </td>
              </tr>
            </ng-template>
          </p-table>

          @if (canWriteConversions()) {
            <div [formGroup]="newConversion" class="item-purchasing-tab__add">
              <label class="inventory-field" for="purchasing-conversion-from">
                {{ 'itemUnitConversions.from' | translate }}
                <p-select
                  inputId="purchasing-conversion-from"
                  [placeholder]="'itemUnitConversions.fromPlaceholder' | translate"
                  formControlName="fromUomId"
                  [options]="unitsOfMeasure()"
                  optionLabel="name"
                  optionValue="id"
                >
                  <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
                  <ng-template #item let-option>{{ localizedName(option) }}</ng-template>
                </p-select>
              </label>

              <label class="inventory-field" for="purchasing-conversion-to">
                {{ 'itemUnitConversions.to' | translate }}
                <p-select
                  inputId="purchasing-conversion-to"
                  [placeholder]="'itemUnitConversions.toPlaceholder' | translate"
                  formControlName="toUomId"
                  [options]="unitsOfMeasure()"
                  optionLabel="name"
                  optionValue="id"
                >
                  <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
                  <ng-template #item let-option>{{ localizedName(option) }}</ng-template>
                </p-select>
              </label>

              <label class="inventory-field" for="purchasing-conversion-factor">
                {{ 'itemUnitConversions.factor' | translate }}
                <p-inputnumber
                  inputId="purchasing-conversion-factor"
                  [placeholder]="'itemUnitConversions.factorPlaceholder' | translate"
                  formControlName="factor"
                  [min]="0.000001"
                  [maxFractionDigits]="6"
                  [showButtons]="false"
                />
              </label>

              <label class="inventory-field" for="purchasing-conversion-type">
                {{ 'itemUnitConversions.type' | translate }}
                <p-select
                  inputId="purchasing-conversion-type"
                  [placeholder]="'itemUnitConversions.typePlaceholder' | translate"
                  formControlName="conversionType"
                  [options]="conversionTypes"
                >
                  <ng-template #selectedItem let-value>{{ 'unitConversionType.' + value | translate }}</ng-template>
                  <ng-template #item let-value>{{ 'unitConversionType.' + value | translate }}</ng-template>
                </p-select>
              </label>

              <p-button
                type="button"
                icon="pi pi-plus"
                [label]="'itemUnitConversions.add' | translate"
                [disabled]="newConversion.invalid || addingConversion()"
                (onClick)="addConversion()"
              />
            </div>
          }
        </section>
      }

      @if (canReadParLevels()) {
        <section class="item-purchasing-tab__panel" aria-labelledby="purchasing-par-levels">
          <div class="item-purchasing-tab__panel-header">
            <h2 class="inventory-section-title" id="purchasing-par-levels">
              {{ 'replenishment.parLevels' | translate }}
            </h2>
            @if (canWriteParLevels()) {
              <p-button
                size="small"
                icon="pi pi-plus"
                [label]="'replenishment.createParLevel' | translate"
                (onClick)="openParLevel(null)"
              />
            }
          </div>
          <p class="item-purchasing-tab__hint">{{ 'replenishment.parLevelHint' | translate }}</p>

          <p-table [value]="parLevels()" dataKey="id" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th>{{ 'replenishment.method' | translate }}</th>
                <th class="item-purchasing-tab__num">{{ 'replenishment.onHand' | translate }}</th>
                <th class="item-purchasing-tab__num">{{ 'consignment.reorderPoint' | translate }}</th>
                <th class="item-purchasing-tab__num">{{ 'replenishment.par' | translate }}</th>
                <th class="item-purchasing-tab__num">{{ 'replenishment.safetyStock' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-level>
              <tr>
                <td>
                  {{ level.warehouseName }}
                  @if (level.isBreached) {
                    <p-tag severity="danger" [value]="'replenishment.below' | translate" />
                  }
                </td>
                <td>{{ 'replenishment.methodValue.' + level.method | translate }}</td>
                <td class="item-purchasing-tab__num">{{ level.quantityOnHand | number: '1.0-4' }}</td>
                <td class="item-purchasing-tab__num">{{ level.reorderPoint | number: '1.0-4' }}</td>
                <td class="item-purchasing-tab__num">{{ level.parQuantity | number: '1.0-4' }}</td>
                <td class="item-purchasing-tab__num">
                  {{ level.safetyStock !== null ? (level.safetyStock | number: '1.0-4') : '—' }}
                </td>
                <td>
                  @if (canWriteParLevels()) {
                    <p-button
                      size="small"
                      [text]="true"
                      icon="pi pi-pencil"
                      [label]="'common.edit' | translate"
                      (onClick)="openParLevel(level)"
                    />
                    <p-button
                      size="small"
                      severity="danger"
                      [text]="true"
                      icon="pi pi-times"
                      [label]="'replenishment.deactivate' | translate"
                      (onClick)="deactivateParLevel(level)"
                    />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7" class="item-purchasing-tab__muted">
                  {{ 'replenishment.emptySubtitle' | translate }}
                </td>
              </tr>
            </ng-template>
          </p-table>
        </section>
      }

      <section class="item-purchasing-tab__panel" aria-labelledby="purchasing-suppliers">
        <h2 class="inventory-section-title" id="purchasing-suppliers">
          {{ 'item360.suppliers.title' | translate }}
        </h2>

        @if (suppliers().length) {
          <p-table [value]="suppliers()" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'item360.suppliers.supplier' | translate }}</th>
                <th>{{ 'item360.suppliers.leadTime' | translate }}</th>
                <th class="item-purchasing-tab__num">{{ 'item360.suppliers.catalogPrice' | translate }}</th>
                <th class="item-purchasing-tab__num">{{ 'item360.suppliers.lastReceiptCost' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-supplier>
              <tr>
                <td>
                  {{ supplier.supplierCode }}
                  <span class="item-purchasing-tab__muted">{{ supplier.supplierName }}</span>
                  @if (supplier.isPreferred) {
                    <p-tag severity="info" [value]="'item360.suppliers.preferred' | translate" />
                  }
                </td>
                <td>
                  {{
                    supplier.leadTimeDays !== null
                      ? supplier.leadTimeDays + ' ' + ('item360.cover.days' | translate)
                      : '—'
                  }}
                </td>
                <td class="item-purchasing-tab__num">
                  @if (supplier.lastPrice !== null) {
                    {{ supplier.lastPrice | number: '1.2-4' }} {{ supplier.currency }}
                    <span class="item-purchasing-tab__muted">
                      {{ supplier.lastPriceEffectiveDate | date: 'mediumDate' }}
                    </span>
                  } @else {
                    —
                  }
                </td>
                <td class="item-purchasing-tab__num">
                  @if (supplier.lastReceiptUnitCost !== null) {
                    {{ supplier.lastReceiptUnitCost | number: '1.2-4' }}
                    <span class="item-purchasing-tab__muted">{{ supplier.lastReceiptAt | date: 'mediumDate' }}</span>
                  } @else {
                    —
                  }
                </td>
                <td>
                  @if (canOrder()) {
                    <p-button
                      size="small"
                      [text]="true"
                      icon="pi pi-shopping-cart"
                      [label]="'item360.actions.order' | translate"
                      [routerLink]="['/purchase-orders/new']"
                      [queryParams]="orderParamsFor(supplier.supplierId)"
                    />
                  }
                  @if (termsFor(supplier.supplierId); as terms) {
                    @if (canWriteTerms()) {
                      <p-button
                        size="small"
                        [text]="true"
                        icon="pi pi-pencil"
                        [label]="'supplierItems.editTerms' | translate"
                        (onClick)="openTerms(terms)"
                      />
                    }
                  } @else {
                    <p-button
                      size="small"
                      [text]="true"
                      icon="pi pi-book"
                      [label]="'item360.suppliers.catalog' | translate"
                      [routerLink]="['/suppliers', supplier.supplierId, 'catalog']"
                    />
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        } @else {
          <p class="item-purchasing-tab__muted">{{ 'item360.suppliers.empty' | translate }}</p>
        }
      </section>

      <his-inventory-drawer
        [(visible)]="termsDrawerOpen"
        [header]="'supplierItems.editTerms' | translate"
        [busy]="savingTerms()"
      >
        @if (editingTerms(); as terms) {
          <p class="item-purchasing-tab__drawer-subject">
            <strong>{{ terms.itemCode }}</strong>
            <span class="item-purchasing-tab__muted">{{ terms.itemName }}</span>
          </p>
        }

        <div [formGroup]="supplierTerms" class="item-purchasing-tab__drawer-fields">
          <label class="inventory-field" for="purchasing-terms-part">
            {{ 'supplierItems.partNumber' | translate }}
            <input id="purchasing-terms-part" pInputText formControlName="supplierPartNumber" [placeholder]="'supplierItems.partNumberPlaceholder' | translate" />
          </label>

          <label class="inventory-field" for="purchasing-terms-pack">
            {{ 'supplierItems.packSize' | translate }}
            <p-inputnumber
              inputId="purchasing-terms-pack"
              [placeholder]="'supplierItems.packSizePlaceholder' | translate"
              formControlName="packSize"
              [min]="0"
              [maxFractionDigits]="4"
              [showButtons]="false"
            />
          </label>

          <label class="inventory-field" for="purchasing-terms-lead">
            {{ 'supplierItems.leadTimeDays' | translate }}
            <p-inputnumber
              inputId="purchasing-terms-lead"
              [placeholder]="'supplierItems.leadTimeDaysPlaceholder' | translate"
              formControlName="leadTimeDays"
              [min]="0"
              [showButtons]="false"
            />
          </label>

          <label class="inventory-field" for="purchasing-terms-moq">
            {{ 'supplierItems.moq' | translate }}
            <p-inputnumber
              inputId="purchasing-terms-moq"
              [placeholder]="'supplierItems.moqPlaceholder' | translate"
              formControlName="minimumOrderQuantity"
              [min]="0"
              [maxFractionDigits]="4"
              [showButtons]="false"
            />
          </label>

          <label class="inventory-checkbox" for="purchasing-terms-preferred">
            <p-checkbox inputId="purchasing-terms-preferred" formControlName="isPreferred" [binary]="true" />
            {{ 'supplierItems.preferred' | translate }}
          </label>

          <label class="inventory-checkbox" for="purchasing-terms-approved">
            <p-checkbox inputId="purchasing-terms-approved" formControlName="isApproved" [binary]="true" />
            {{ 'supplierItems.approved' | translate }}
          </label>
        </div>

        <ng-container footer>
          <p-button
            type="button"
            severity="secondary"
            [text]="true"
            [label]="'common.cancel' | translate"
            [disabled]="savingTerms()"
            (onClick)="termsDrawerOpen.set(false)"
          />
          <p-button
            type="button"
            [label]="'common.save' | translate"
            [loading]="savingTerms()"
            [disabled]="savingTerms()"
            (onClick)="saveTerms()"
          />
        </ng-container>
      </his-inventory-drawer>

      <his-inventory-drawer
        [(visible)]="parDrawerOpen"
        [header]="(editingParLevel() ? 'replenishment.editParLevel' : 'replenishment.createParLevel') | translate"
        [busy]="savingParLevel()"
      >
        <div [formGroup]="parLevel" class="item-purchasing-tab__drawer-fields">
          @if (!editingParLevel()) {
            <label class="inventory-field" for="purchasing-par-warehouse">
              {{ 'common.warehouse' | translate }}
              <p-select
                inputId="purchasing-par-warehouse"
                [placeholder]="'common.warehousePlaceholder' | translate"
                formControlName="warehouseId"
                [options]="warehousesWithoutLevel()"
                optionLabel="name"
                optionValue="id"
              >
                <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
                <ng-template #item let-option>{{ localizedName(option) }}</ng-template>
              </p-select>
            </label>

            <label class="inventory-field" for="purchasing-par-method">
              {{ 'replenishment.method' | translate }}
              <p-select
                inputId="purchasing-par-method"
                [placeholder]="'replenishment.methodPlaceholder' | translate"
                formControlName="method"
                [options]="methodOptions"
                optionLabel="label"
                optionValue="value"
              />
            </label>
          }

          <label class="inventory-field" for="purchasing-par-reorder">
            {{ 'consignment.reorderPoint' | translate }}
            <p-inputnumber
              inputId="purchasing-par-reorder"
              [placeholder]="'consignment.reorderPointPlaceholder' | translate"
              formControlName="reorderPoint"
              [min]="0"
              [maxFractionDigits]="4"
              [showButtons]="false"
            />
          </label>

          <label class="inventory-field" for="purchasing-par-quantity">
            {{ 'replenishment.par' | translate }}
            <p-inputnumber
              inputId="purchasing-par-quantity"
              [placeholder]="'replenishment.parPlaceholder' | translate"
              formControlName="parQuantity"
              [min]="0"
              [maxFractionDigits]="4"
              [showButtons]="false"
            />
            <p class="item-purchasing-tab__hint">{{ 'replenishment.parAboveReorderHint' | translate }}</p>
          </label>

          <label class="inventory-field" for="purchasing-par-safety">
            {{ 'replenishment.safetyStock' | translate }}
            <p-inputnumber
              inputId="purchasing-par-safety"
              [placeholder]="'replenishment.safetyStockPlaceholder' | translate"
              formControlName="safetyStock"
              [min]="0"
              [maxFractionDigits]="4"
              [showButtons]="false"
            />
          </label>

          <label class="inventory-field" for="purchasing-par-notes">
            {{ 'replenishment.notes' | translate }}
            <input id="purchasing-par-notes" pInputText formControlName="notes" [placeholder]="'replenishment.notesPlaceholder' | translate" />
          </label>
        </div>

        <ng-container footer>
          <p-button
            type="button"
            severity="secondary"
            [text]="true"
            [label]="'common.cancel' | translate"
            [disabled]="savingParLevel()"
            (onClick)="parDrawerOpen.set(false)"
          />
          <p-button
            type="button"
            [label]="'common.save' | translate"
            [loading]="savingParLevel()"
            [disabled]="parLevel.invalid || savingParLevel()"
            (onClick)="saveParLevel()"
          />
        </ng-container>
      </his-inventory-drawer>
    </div>
  `,
  styleUrl: './item-purchasing-tab.component.scss',
})
export class ItemPurchasingTabComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly itemService = inject(ItemService);
  private readonly replenishmentService = inject(ReplenishmentService);
  private readonly supplierService = inject(SupplierService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly permissionService = inject(PermissionService);
  private readonly confirmDialog = inject(ConfirmDialogService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);

  /** The item as the page's single `/360` read returned it. */
  readonly itemRecord = input.required<Item>();

  /**
   * The supplier rows from that same read -- commercial terms, already summarised per supplier.
   * Mutable because `p-table` declares its `value` that way; nothing here writes to it.
   */
  readonly suppliers = input<Item360Supplier[]>([]);

  /** The warehouse to prefill a purchase order with, as the page worked it out. */
  readonly orderParams = input<Record<string, string>>({});

  /** Raised after a successful save so the page can re-read the item it is showing. */
  readonly saved = output<void>();

  private readonly reorderSection = viewChild.required<InventoryEditSectionComponent>('reorderSection');

  /** The item whose conversions are loaded, so a re-read of the same item does not refetch them. */
  private loadedFor: string | null = null;

  protected readonly conversionTypes = UNIT_CONVERSION_TYPES;

  protected readonly methodOptions = REPLENISHMENT_METHODS.map((value) => ({
    value,
    label: this.translate.instant(`replenishment.methodValue.${value}`),
  }));

  protected readonly conversions = signal<ItemUnitConversion[]>([]);
  protected readonly unitsOfMeasure = signal<UnitOfMeasure[]>([]);
  protected readonly addingConversion = signal(false);
  protected readonly savingReorder = signal(false);
  protected readonly reorderError = signal<string | null>(null);

  protected readonly supplierTermsRows = signal<SupplierItem[]>([]);
  protected readonly termsDrawerOpen = signal(false);
  protected readonly editingTerms = signal<SupplierItem | null>(null);
  protected readonly savingTerms = signal(false);

  protected readonly parLevels = signal<StockParLevel[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly parDrawerOpen = signal(false);
  protected readonly editingParLevel = signal<StockParLevel | null>(null);
  protected readonly savingParLevel = signal(false);

  /**
   * One par level per warehouse is the rule the backend enforces, so offering a warehouse that
   * already has one only produces a rejected save.
   */
  protected readonly warehousesWithoutLevel = computed(() => {
    const taken = new Set(this.parLevels().map((level) => level.warehouseId));
    return this.warehouses().filter((warehouse) => !taken.has(warehouse.id));
  });

  protected readonly reorder = this.formBuilder.nonNullable.group({
    minQuantity: [null as number | null, [Validators.min(0)]],
    unitsPerCarton: [null as number | null, [Validators.min(0.01)]],
  });

  protected readonly supplierTerms = this.formBuilder.nonNullable.group({
    supplierPartNumber: [''],
    packSize: [null as number | null, [Validators.min(0)]],
    leadTimeDays: [null as number | null, [Validators.min(0)]],
    minimumOrderQuantity: [null as number | null, [Validators.min(0)]],
    isApproved: [true],
    isPreferred: [false],
  });

  protected readonly parLevel = this.formBuilder.nonNullable.group({
    warehouseId: ['', [Validators.required]],
    method: [REPLENISHMENT_METHODS[0] as ReplenishmentMethod, [Validators.required]],
    reorderPoint: [0 as number | null, [Validators.required, Validators.min(0)]],
    parQuantity: [0 as number | null, [Validators.required, Validators.min(0)]],
    safetyStock: [null as number | null],
    notes: [''],
  });

  protected readonly newConversion = this.formBuilder.nonNullable.group({
    fromUomId: [null as string | null, [Validators.required]],
    toUomId: [null as string | null, [Validators.required]],
    factor: [null as number | null, [Validators.required, Validators.min(0.000001)]],
    conversionType: [UNIT_CONVERSION_TYPES[0], [Validators.required]],
  });

  constructor() {
    effect(() => {
      const item = this.itemRecord();

      this.reorder.reset(
        { minQuantity: item.minQuantity, unitsPerCarton: item.unitsPerCarton },
        { emitEvent: false },
      );
    });

    // Keyed on the item's id: the page hands down a fresh object after every save, and a conversion
    // does not change because a reorder point did. A required input is also not readable from the
    // constructor, so this is the earliest correct place for the read.
    effect(() => {
      const id = this.itemRecord().id;

      untracked(() => {
        if (this.loadedFor === id) return;
        this.loadedFor = id;

        if (this.canReadConversions()) this.loadConversions(id);
        if (this.canReadParLevels()) this.loadParLevels(id);
        if (this.canReadTerms()) this.loadSupplierTerms(id);
      });
    });

    if (this.canWriteConversions()) {
      this.itemService.listUnitsOfMeasure().subscribe((units) => this.unitsOfMeasure.set(units));
    }

    if (this.canWriteParLevels()) {
      this.warehouseService.list().subscribe((warehouses) => this.warehouses.set(warehouses));
    }
  }

  protected canReadConversions(): boolean {
    return this.permissionService.hasPermission('inventory:unit-conversions:read');
  }

  protected canWriteConversions(): boolean {
    return this.permissionService.hasPermission('inventory:unit-conversions:write');
  }

  protected canReadParLevels(): boolean {
    return this.permissionService.hasPermission('inventory:parlevels:read');
  }

  protected canWriteParLevels(): boolean {
    return this.permissionService.hasPermission('inventory:parlevels:write');
  }

  protected canReadTerms(): boolean {
    return this.permissionService.hasPermission('inventory:supplier-items:read');
  }

  protected canWriteTerms(): boolean {
    return this.permissionService.hasPermission('inventory:supplier-items:write');
  }

  /**
   * The catalogue row behind a supplier on the /360 list, or null when the link exists only as
   * purchasing history. The two lists are joined on the supplier, which is unique per item.
   */
  protected termsFor(supplierId: string): SupplierItem | null {
    return this.supplierTermsRows().find((row) => row.supplierId === supplierId) ?? null;
  }

  protected canOrder(): boolean {
    return this.permissionService.hasPermission('inventory:purchase-orders:write');
  }

  protected orderParamsFor(supplierId: string): Record<string, string> {
    return { ...this.orderParams(), supplierId };
  }

  /** Picks the Arabic name in Arabic mode, falling back to the English one. */
  protected localizedName(entity: { name: string; arabicName?: string | null }): string {
    return this.languageService.language() === 'ar' && entity.arabicName ? entity.arabicName : entity.name;
  }

  protected quantityLabel(value: number | null): string | null {
    return value === null ? null : String(value);
  }

  protected saveReorder(): void {
    const { minQuantity, unitsPerCarton } = this.reorder.getRawValue();

    this.savingReorder.set(true);
    this.reorderError.set(null);

    const changes = { minQuantity, unitsPerCarton };

    this.itemService.update(withSectionChanges(toUpdateItemRequest(this.itemRecord()), changes)).subscribe({
      next: () => {
        this.savingReorder.set(false);
        this.reorderSection().editCompleted();
        this.saved.emit();
      },
      error: () => {
        this.savingReorder.set(false);
        this.reorderError.set(this.translate.instant('items.form.saveError'));
      },
    });
  }

  protected addConversion(): void {
    const { fromUomId, toUomId, factor, conversionType } = this.newConversion.getRawValue();

    if (this.newConversion.invalid || !fromUomId || !toUomId || factor === null) return;

    this.addingConversion.set(true);

    this.itemService
      .createUnitConversion(
        this.itemRecord().id,
        {
          fromUomId,
          toUomId,
          factor,
          conversionType,
          effectiveDate: localDateKey(),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.addingConversion.set(false);
          this.toastService.success(this.translate.instant('itemUnitConversions.addedToast'));
          this.newConversion.reset({ conversionType: UNIT_CONVERSION_TYPES[0] });
          this.loadConversions();
        },
        error: () => {
          this.addingConversion.set(false);
          this.toastService.error(this.translate.instant('itemUnitConversions.saveError'));
        },
      });
  }

  /**
   * Asks first: a conversion is what turns a purchase pack into stock units, so removing one
   * silently changes the arithmetic on every future receipt of this item.
   */
  protected async removeConversion(conversion: ItemUnitConversion): Promise<void> {
    const confirmed = await this.confirmDialog.confirm({
      title: this.translate.instant('itemUnitConversions.removeConfirmTitle'),
      message: this.translate.instant('itemUnitConversions.removeConfirmMessage', {
        from: conversion.fromUomCode,
        to: conversion.toUomCode,
      }),
      variant: 'danger',
    });

    if (!confirmed) return;

    this.itemService.deleteUnitConversion(this.itemRecord().id, conversion.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('itemUnitConversions.removedToast'));
        this.loadConversions();
      },
      error: () => this.toastService.error(this.translate.instant('itemUnitConversions.saveError')),
    });
  }

  protected openTerms(terms: SupplierItem): void {
    this.editingTerms.set(terms);

    this.supplierTerms.reset({
      supplierPartNumber: terms.supplierPartNumber ?? '',
      packSize: terms.packSize,
      leadTimeDays: terms.leadTimeDays,
      minimumOrderQuantity: terms.minimumOrderQuantity,
      isApproved: terms.isApproved,
      isPreferred: terms.isPreferred,
    });

    this.termsDrawerOpen.set(true);
  }

  /**
   * The endpoint writes the whole record, so the price, its effective date and the purchase unit --
   * none of which this drawer shows -- are carried over from the row as last read rather than
   * omitted and cleared.
   */
  protected saveTerms(): void {
    const terms = this.editingTerms();

    if (!terms || this.supplierTerms.invalid) return;

    const { supplierPartNumber, packSize, leadTimeDays, minimumOrderQuantity, isApproved, isPreferred } =
      this.supplierTerms.getRawValue();

    this.savingTerms.set(true);

    this.supplierService
      .updateCatalogItem(terms.id, {
        ...toUpdateSupplierItemRequest(terms),
        supplierPartNumber: supplierPartNumber.trim() || null,
        packSize,
        leadTimeDays,
        minimumOrderQuantity,
        isApproved,
        isPreferred,
      })
      .subscribe({
        next: () => {
          this.savingTerms.set(false);
          this.termsDrawerOpen.set(false);
          this.toastService.success(this.translate.instant('supplierItems.savedToast'));
          this.loadSupplierTerms();
        },
        error: () => {
          this.savingTerms.set(false);
          this.toastService.error(this.translate.instant('supplierItems.saveError'));
        },
      });
  }

  /** Null opens the drawer for a new level; a row opens it on that row's figures. */
  protected openParLevel(level: StockParLevel | null): void {
    this.editingParLevel.set(level);

    this.parLevel.reset({
      warehouseId: level?.warehouseId ?? '',
      method: level?.method ?? REPLENISHMENT_METHODS[0],
      reorderPoint: level?.reorderPoint ?? 0,
      parQuantity: level?.parQuantity ?? 0,
      safetyStock: level?.safetyStock ?? null,
      notes: level?.notes ?? '',
    });

    this.parDrawerOpen.set(true);
  }

  protected saveParLevel(): void {
    if (this.parLevel.invalid) return;

    const { warehouseId, method, reorderPoint, parQuantity, safetyStock, notes } = this.parLevel.getRawValue();

    if (reorderPoint === null || parQuantity === null) return;

    const existing = this.editingParLevel();

    // An existing level keeps its warehouse and method: moving a level between warehouses is a
    // different act from retuning one, and the update endpoint accepts neither field.
    const request = existing
      ? this.replenishmentService.updateParLevel(existing.id, {
          reorderPoint,
          parQuantity,
          safetyStock,
          notes: notes || null,
        })
      : this.replenishmentService.createParLevel(
          {
            itemId: this.itemRecord().id,
            warehouseId,
            method,
            reorderPoint,
            parQuantity,
            safetyStock,
            locationId: null,
            notes: notes || null,
          },
          crypto.randomUUID(),
        );

    this.savingParLevel.set(true);

    request.subscribe({
      next: () => {
        this.savingParLevel.set(false);
        this.parDrawerOpen.set(false);
        this.toastService.success(this.translate.instant('replenishment.savedToast'));
        this.loadParLevels();
      },
      error: () => {
        this.savingParLevel.set(false);
        this.toastService.error(this.translate.instant('replenishment.saveError'));
      },
    });
  }

  /**
   * Asks first: without a level, that warehouse falls back to the item's global minimum, which is
   * typically sized for the main store rather than for a ward cupboard.
   */
  protected async deactivateParLevel(level: StockParLevel): Promise<void> {
    const confirmed = await this.confirmDialog.confirm({
      title: this.translate.instant('replenishment.deactivateConfirmTitle'),
      message: this.translate.instant('replenishment.deactivateConfirmMessage'),
      variant: 'danger',
    });

    if (!confirmed) return;

    this.replenishmentService.deactivateParLevel(level.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('replenishment.deactivatedToast'));
        this.loadParLevels();
      },
      error: () => this.toastService.error(this.translate.instant('replenishment.saveError')),
    });
  }

  private loadSupplierTerms(itemId = this.itemRecord().id): void {
    this.supplierService.listSuppliersForItem(itemId).subscribe((rows) => this.supplierTermsRows.set(rows));
  }

  private loadParLevels(itemId = this.itemRecord().id): void {
    this.replenishmentService.listParLevels({ itemId }).subscribe((levels) => this.parLevels.set(levels));
  }

  private loadConversions(itemId = this.itemRecord().id): void {
    this.itemService.listUnitConversions(itemId).subscribe((conversions) => this.conversions.set(conversions));
  }
}
