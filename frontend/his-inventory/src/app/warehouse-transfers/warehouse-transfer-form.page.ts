import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {LanguageService, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryFormPageComponent } from '../shared/inventory-form-page.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { WarehouseTransferService } from './warehouse-transfer.service';

@Component({
  selector: 'his-inventory-warehouse-transfer-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormPageComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page bare>
      <div class="warehouse-transfer-form">
      <his-inventory-form-page
        [title]="'warehouseTransfers.form.title' | translate"
        [subtitle]="'warehouseTransfers.form.subtitle' | translate"
        backLink="/warehouse-transfers"
        [backLabel]="'warehouseTransfers.detail.back' | translate"
        [submitLabel]="'warehouseTransfers.form.postTransfer' | translate"
        [saving]="saving()"
        [submitDisabled]="form.invalid"
        [error]="saveError()"
        (submitted)="save()"
        (cancelled)="cancel()"
      >
        <form [formGroup]="form" (ngSubmit)="save()" class="warehouse-transfer-form__form">
            <h2 class="inventory-section-title">{{ 'warehouseTransfers.form.sectionTransferDetails' | translate }}</h2>
            <p class="warehouse-transfer-form__section-hint">{{ 'warehouseTransfers.form.transferDetailsHint' | translate }}</p>

            <div class="warehouse-transfer-form__row">
              <label class="inventory-field" for="xfr-form-source">
                {{ 'warehouseTransfers.form.sourceWarehouse' | translate }}
                <p-select
                  inputId="xfr-form-source"
                  formControlName="sourceWarehouseId"
                  [options]="warehouses()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'warehouseTransfers.form.sourceWarehousePlaceholder' | translate"
                >
                  <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
                  <ng-template #item let-option>
                    <span class="warehouse-transfer-form__option">
                      {{ localizedName(option) }}
                      @if (isDepartment(option)) {
                        <p-tag severity="success" [value]="'warehouseTransfers.form.department' | translate" />
                      }
                    </span>
                  </ng-template>
                </p-select>
              </label>

              <label class="inventory-field" for="xfr-form-destination">
                {{ 'warehouseTransfers.form.destinationWarehouse' | translate }}
                <p-select
                  inputId="xfr-form-destination"
                  formControlName="destinationWarehouseId"
                  [options]="warehouses()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'warehouseTransfers.form.destinationWarehousePlaceholder' | translate"
                >
                  <ng-template #selectedItem let-option>{{ localizedName(option) }}</ng-template>
                  <ng-template #item let-option>
                    <span class="warehouse-transfer-form__option">
                      {{ localizedName(option) }}
                      @if (isDepartment(option)) {
                        <p-tag severity="success" [value]="'warehouseTransfers.form.department' | translate" />
                      }
                    </span>
                  </ng-template>
                </p-select>
              </label>

              <label class="inventory-field" for="xfr-form-reference">
                {{ 'warehouseTransfers.form.referenceNumber' | translate }}
                <input
                  id="xfr-form-reference"
                  pInputText
                  formControlName="referenceNumber"
                  [placeholder]="'warehouseTransfers.form.referenceNumberPlaceholder' | translate"
                />
                <p class="warehouse-transfer-form__field-hint">
                  {{ 'warehouseTransfers.form.referenceNumberHint' | translate }}
                </p>
              </label>
            </div>

            @if (sameWarehouseError()) {
              <p class="warehouse-transfer-form__error">{{ 'warehouseTransfers.form.sameWarehouseError' | translate }}</p>
            }

            <h2 class="inventory-section-title">{{ 'warehouseTransfers.form.sectionLines' | translate }}</h2>
            <p class="warehouse-transfer-form__section-hint">{{ 'warehouseTransfers.form.linesHint' | translate }}</p>

            <div formArrayName="lines" class="warehouse-transfer-form__lines">
              @for (line of lines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="warehouse-transfer-form__line">
                  <label class="inventory-field" [attr.for]="'xfr-form-line-item-' + i">
                    {{ 'common.item' | translate }}
                    <p-select
                      [inputId]="'xfr-form-line-item-' + i"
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
                  </label>

                  <label class="inventory-field" [attr.for]="'xfr-form-line-qty-' + i">
                    {{ 'common.quantity' | translate }}
                    <input [id]="'xfr-form-line-qty-' + i" pInputText type="number" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
                  </label>

                  @if (permissionService.hasPermission('inventory:transfers:write')) {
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

            @if (permissionService.hasPermission('inventory:transfers:write')) {
              <p-button severity="secondary" [outlined]="true" icon="pi pi-plus" [label]="'warehouseTransfers.form.addLine' | translate" (onClick)="addLine()" />
            }

        </form>
      </his-inventory-form-page>
      </div>
    </his-inventory-page>
  `,
  styleUrl: './warehouse-transfer-form.page.scss',
})
export class WarehouseTransferFormPage {
  private readonly warehouseTransferService = inject(WarehouseTransferService);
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

  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly saving = signal(false);

  /** A failed save, shown in the footer beside the button that caused it rather than as a toast. */
  protected readonly saveError = signal<string | null>(null);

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
    this.applyPrefill();
  }

  /** Item 360's "Transfer" (HIS-064) arrives with the item and its warehouse (the source) in the URL. */
  private applyPrefill(): void {
    const params = this.route.snapshot.queryParamMap;
    const itemId = params.get('itemId');
    const warehouseId = params.get('warehouseId');
    if (warehouseId) {
      this.form.patchValue({ sourceWarehouseId: warehouseId });
    }
    if (itemId) {
      this.lines.at(0).patchValue({ itemId });
    }
  }

  protected itemLabel(item: Item | undefined): string {
    return item ? `${item.code} — ${this.localizedName(item)}` : '';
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
          this.toastService.success(this.translate.instant('warehouseTransfers.form.postedToast'));
          this.router.navigate(['/warehouse-transfers', created.id]);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.saveError.set(error.error?.detail ?? this.translate.instant('warehouseTransfers.form.postError'));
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
