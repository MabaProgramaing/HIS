import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, LanguageService, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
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
    TranslatePipe,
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
            [label]="'warehouseTransfers.detail.back' | translate"
            routerLink="/warehouse-transfers"
          />
          <h1>{{ 'warehouseTransfers.form.title' | translate }}</h1>
          <p class="warehouse-transfer-form__subtitle">
            {{ 'warehouseTransfers.form.subtitle' | translate }}
          </p>
        </header>

        <p-card>
          <form [formGroup]="form" (ngSubmit)="save()" class="warehouse-transfer-form__form">
            <div class="warehouse-transfer-form__section-title">{{ 'warehouseTransfers.form.sectionTransferDetails' | translate }}</div>
            <p class="warehouse-transfer-form__section-hint">{{ 'warehouseTransfers.form.transferDetailsHint' | translate }}</p>

            <div class="warehouse-transfer-form__row">
              <label class="warehouse-transfer-form__field" for="xfr-form-source">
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

              <label class="warehouse-transfer-form__field" for="xfr-form-destination">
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

              <label class="warehouse-transfer-form__field" for="xfr-form-reference">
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

            <div class="warehouse-transfer-form__section-title">{{ 'warehouseTransfers.form.sectionLines' | translate }}</div>
            <p class="warehouse-transfer-form__section-hint">{{ 'warehouseTransfers.form.linesHint' | translate }}</p>

            <div formArrayName="lines" class="warehouse-transfer-form__lines">
              @for (line of lines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="warehouse-transfer-form__line">
                  <label class="warehouse-transfer-form__field" [attr.for]="'xfr-form-line-item-' + i">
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

                  <label class="warehouse-transfer-form__field" [attr.for]="'xfr-form-line-qty-' + i">
                    {{ 'common.quantity' | translate }}
                    <input [id]="'xfr-form-line-qty-' + i" pInputText type="number" formControlName="quantity" />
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

            <div class="warehouse-transfer-form__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="cancel()" />
              @if (permissionService.hasPermission('inventory:transfers:write')) {
                <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" [label]="'warehouseTransfers.form.postTransfer' | translate" />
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
          this.toastService.error(error.error?.detail ?? this.translate.instant('warehouseTransfers.form.postError'));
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
