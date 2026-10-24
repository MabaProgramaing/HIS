import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import {ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryFormPageComponent } from '../shared/inventory-form-page.component';
import { Item, UnitOfMeasure } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  REQUISITION_LINE_URGENCIES,
  REQUISITION_PRIORITIES,
  RequisitionLineUrgency,
  PurchaseRequisitionPriority,
} from './requisition.models';
import { RequisitionService } from './requisition.service';

/** P51: create a purchase requisition (Draft). */
@Component({
  selector: 'his-inventory-requisition-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    InventoryPageComponent,
    InventoryFormPageComponent,
    ReactiveFormsModule,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page bare>
      <his-inventory-form-page
        [title]="'requisitions.newButton' | translate"
        backLink="/requisitions"
        [backLabel]="'requisitions.backToList' | translate"
        [submitLabel]="'requisitions.createDraft' | translate"
        [saving]="saving()"
        [submitDisabled]="form.invalid"
        [error]="saveError()"
        (submitted)="save()"
        (cancelled)="cancel()"
      >
        <form [formGroup]="form" (ngSubmit)="save()" class="requisition-form__form">
            <label class="inventory-field" for="req-warehouse">
              {{ 'requisitions.departmentWarehouse' | translate }} <span aria-hidden="true">*</span>
              <p-select
                inputId="req-warehouse"
                formControlName="departmentWarehouseId"
                [options]="warehouses()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'requisitions.departmentWarehouse' | translate"
              />
            </label>
            @if (selectedWarehouseHasNoFacility()) {
              <p class="requisition-form__warning">{{ 'requisitions.noFacilityWarning' | translate }}</p>
            }

            <label class="inventory-field" for="req-priority">
              {{ 'requisitions.priority' | translate }}
              <p-select inputId="req-priority" formControlName="priority" [placeholder]="'common.choosePlaceholder' | translate" [options]="priorities">
                <ng-template #selectedItem let-v>{{ 'requisitionPriority.' + v | translate }}</ng-template>
                <ng-template #item let-v>{{ 'requisitionPriority.' + v | translate }}</ng-template>
              </p-select>
            </label>

            <label class="inventory-field">
              {{ 'requisitions.businessPurpose' | translate }}
              <input pInputText formControlName="businessPurpose" />
            </label>

            <h2 class="inventory-section-title">{{ 'requisitions.lines' | translate }}</h2>
            <div formArrayName="lines" class="requisition-form__lines">
              @for (line of lines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="requisition-form__line">
                  <label class="inventory-field" [attr.for]="'req-item-' + i">
                    {{ 'common.item' | translate }}
                    <p-select
                      [inputId]="'req-item-' + i"
                      formControlName="itemId"
                      [options]="items()"
                      optionLabel="code"
                      optionValue="id"
                      filter="true"
                      filterBy="code,name"
                      [placeholder]="'items.list.searchPlaceholder' | translate"
                    />
                  </label>
                  <label class="inventory-field" [attr.for]="'req-uom-' + i">
                    {{ 'items.form.uomLabel' | translate }}
                    <p-select
                      [inputId]="'req-uom-' + i"
                      formControlName="requestedUomId"
                      [options]="unitsOfMeasure()"
                      optionLabel="code"
                      optionValue="id"
                      [placeholder]="'items.form.uomLabel' | translate"
                    />
                  </label>
                  <label class="inventory-field">
                    {{ 'requisitions.quantity' | translate }}
                    <input pInputText type="number" step="0.0001" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
                  </label>
                  <label class="inventory-field">
                    {{ 'requisitions.estimatedUnitCost' | translate }}
                    <input pInputText type="number" step="0.0001" formControlName="estimatedUnitCost" />
                  </label>
                  <label class="inventory-field" [attr.for]="'req-urg-' + i">
                    {{ 'requisitions.urgency' | translate }}
                    <p-select [inputId]="'req-urg-' + i" formControlName="urgency" [options]="urgencies">
                      <ng-template #selectedItem let-v>{{ 'requisitionUrgency.' + v | translate }}</ng-template>
                      <ng-template #item let-v>{{ 'requisitionUrgency.' + v | translate }}</ng-template>
                    </p-select>
                  </label>
                  <label class="inventory-field">
                    {{ 'requisitions.justification' | translate }}
                    <input pInputText formControlName="justification" />
                  </label>
                  <p-button
                    severity="danger"
                    [text]="true"
                    icon="pi pi-trash"
                    (onClick)="removeLine(i)"
                    [disabled]="lines.length === 1"
                  />
                </div>
              }
              <p-button
                severity="secondary"
                [text]="true"
                icon="pi pi-plus"
                [label]="'requisitions.addLine' | translate"
                (onClick)="addLine()"
              />
            </div>

        </form>
      </his-inventory-form-page>
    </his-inventory-page>
  `,
  styleUrl: './requisitions.page.scss',
})
export class RequisitionFormPage {
  private readonly requisitionService = inject(RequisitionService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly itemService = inject(ItemService);
  private readonly router = inject(Router);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly unitsOfMeasure = signal<UnitOfMeasure[]>([]);
  protected readonly saving = signal(false);

  /** A failed save, shown in the footer beside the button that caused it rather than as a toast. */
  protected readonly saveError = signal<string | null>(null);
  protected readonly priorities = REQUISITION_PRIORITIES;
  protected readonly urgencies = REQUISITION_LINE_URGENCIES;

  protected readonly form = this.formBuilder.nonNullable.group({
    departmentWarehouseId: [null as string | null, Validators.required],
    priority: ['Routine' as PurchaseRequisitionPriority, Validators.required],
    businessPurpose: [''],
    lines: this.formBuilder.array([this.newLine()]),
  });

  protected get lines(): FormArray {
    return this.form.get('lines') as FormArray;
  }

  constructor() {
    this.warehouseService.list().subscribe((w) => this.warehouses.set(w));
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.itemService.listUnitsOfMeasure().subscribe((uoms) => this.unitsOfMeasure.set(uoms));
  }

  protected selectedWarehouseHasNoFacility(): boolean {
    const id = this.form.controls.departmentWarehouseId.value;
    if (!id) {
      return false;
    }
    const warehouse = this.warehouses().find((w) => w.id === id);
    return warehouse !== undefined && !warehouse.facilityId;
  }

  private newLine() {
    return this.formBuilder.nonNullable.group({
      itemId: [null as string | null, Validators.required],
      requestedUomId: [null as string | null, Validators.required],
      quantity: [1, [Validators.required, Validators.min(0.0001)]],
      estimatedUnitCost: [null as number | null],
      urgency: ['Routine' as RequisitionLineUrgency, Validators.required],
      justification: [''],
    });
  }

  protected addLine(): void {
    this.lines.push(this.newLine());
  }

  protected removeLine(i: number): void {
    this.lines.removeAt(i);
  }

  protected cancel(): void {
    this.router.navigate(['/requisitions']);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }
    const value = this.form.getRawValue();
    if (!value.departmentWarehouseId) {
      return;
    }
    const warehouse = this.warehouses().find((w) => w.id === value.departmentWarehouseId);
    if (!warehouse?.facilityId) {
      this.toastService.error(this.translate.instant('requisitions.noFacilityWarning'));
      return;
    }

    this.saving.set(true);
    this.requisitionService
      .create(
        {
          facilityId: warehouse.facilityId,
          departmentWarehouseId: value.departmentWarehouseId,
          businessPurpose: value.businessPurpose || null,
          priority: value.priority,
          lines: value.lines.map((l) => ({
            itemId: l.itemId ?? '',
            requestedUomId: l.requestedUomId ?? '',
            quantity: Number(l.quantity),
            estimatedUnitCost: l.estimatedUnitCost === null ? null : Number(l.estimatedUnitCost),
            requiredByDate: null,
            justification: l.justification || null,
            urgency: l.urgency,
            specNotes: null,
            preferredSupplierId: null,
            costCenterRef: null,
            budgetRef: null,
          })),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (r) => {
          this.toastService.success(this.translate.instant('requisitions.createdToast'));
          this.router.navigate(['/requisitions', r.id]);
        },
        error: () => {
          this.saveError.set(this.translate.instant('requisitions.createError'));
          this.saving.set(false);
        },
      });
  }
}
