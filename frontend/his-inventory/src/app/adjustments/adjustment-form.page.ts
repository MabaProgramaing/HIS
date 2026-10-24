import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import {ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryFormPageComponent } from '../shared/inventory-form-page.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { ADJUSTMENT_REASON_CODES } from './adjustment.models';
import { AdjustmentService } from './adjustment.service';

/** P49: create an inventory adjustment (Draft). */
@Component({
  selector: 'his-inventory-adjustment-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    InventoryPageComponent,
    InventoryFormPageComponent,
    ReactiveFormsModule,
    ButtonModule,
    InputTextModule,
    SelectModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page bare>
      <his-inventory-form-page
        [title]="'adjustments.newButton' | translate"
        backLink="/adjustments"
        [backLabel]="'adjustments.backToList' | translate"
        [submitLabel]="'adjustments.createDraft' | translate"
        [saving]="saving()"
        [submitDisabled]="form.invalid"
        [error]="saveError()"
        (submitted)="save()"
        (cancelled)="cancel()"
      >
        <form [formGroup]="form" (ngSubmit)="save()" class="adjustment-form__form">
          <section class="adjustment-form__section">
            <div class="inventory-control-grid">
              <label class="inventory-field" for="adj-warehouse">
                {{ 'common.warehouse' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="adj-warehouse"
                  formControlName="warehouseId"
                  [options]="warehouses()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'common.warehouse' | translate"
                />
              </label>
              <label class="inventory-field" for="adj-note">
                {{ 'adjustments.noteLabel' | translate }}
                <input id="adj-note" pInputText formControlName="note" [placeholder]="'common.notesPlaceholder' | translate" />
              </label>
            </div>
          </section>

          <section class="adjustment-form__section">
            <h2 class="inventory-section-title">{{ 'adjustments.lines' | translate }}</h2>

            <!-- A grid rather than a wrapping flex row. The five controls previously wrapped at
                 whatever width they happened to reach, so the same field landed in a different
                 place on each line and the columns stopped reading as columns. -->
            <div formArrayName="lines" class="adjustment-form__lines">
              @for (line of lines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="adjustment-form__line">
                  <label class="inventory-field" [attr.for]="'adj-item-' + i">
                    {{ 'common.item' | translate }}
                    <p-select
                      [inputId]="'adj-item-' + i"
                      formControlName="itemId"
                      [options]="items()"
                      optionLabel="code"
                      optionValue="id"
                      filter="true"
                      filterBy="code,name"
                      [placeholder]="'items.list.searchPlaceholder' | translate"
                    />
                  </label>
                  <label class="inventory-field" [attr.for]="'adj-before-' + i">
                    {{ 'adjustments.before' | translate }}
                    <input [id]="'adj-before-' + i" pInputText type="number" formControlName="beforeQuantity" />
                  </label>
                  <label class="inventory-field" [attr.for]="'adj-after-' + i">
                    {{ 'adjustments.after' | translate }}
                    <input [id]="'adj-after-' + i" pInputText type="number" formControlName="afterQuantity" />
                  </label>
                  <label class="inventory-field" [attr.for]="'adj-reason-' + i">
                    {{ 'adjustments.reasonCode' | translate }}
                    <p-select
                      [inputId]="'adj-reason-' + i"
                      formControlName="reasonCode"
                      [options]="reasonCodes"
                      [placeholder]="'adjustments.reasonCode' | translate"
                    >
                      <ng-template #selectedItem let-v>{{ 'adjustmentReason.' + v | translate }}</ng-template>
                      <ng-template #item let-v>{{ 'adjustmentReason.' + v | translate }}</ng-template>
                    </p-select>
                  </label>
                  <p-button
                    severity="danger"
                    [text]="true"
                    icon="pi pi-trash"
                    [ariaLabel]="'adjustments.removeLine' | translate"
                    (onClick)="removeLine(i)"
                    [disabled]="lines.length === 1"
                  />
                </div>
              }

              <p-button
                severity="secondary"
                [text]="true"
                icon="pi pi-plus"
                [label]="'adjustments.addLine' | translate"
                (onClick)="addLine()"
              />
            </div>
          </section>
        </form>
      </his-inventory-form-page>
    </his-inventory-page>
  `,
  styleUrl: './adjustment-form.page.scss',
})
export class AdjustmentFormPage {
  private readonly adjustmentService = inject(AdjustmentService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly itemService = inject(ItemService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly saving = signal(false);
  protected readonly saveError = signal<string | null>(null);
  protected readonly reasonCodes = ADJUSTMENT_REASON_CODES;

  protected readonly form = this.formBuilder.nonNullable.group({
    warehouseId: [null as string | null, Validators.required],
    note: [''],
    lines: this.formBuilder.array([this.newLine()]),
  });

  protected get lines(): FormArray {
    return this.form.get('lines') as FormArray;
  }

  constructor() {
    this.warehouseService.list().subscribe((w) => this.warehouses.set(w));
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.applyPrefill();
  }

  /** Item 360's "Adjust" (HIS-064) arrives with the item and warehouse in the URL. */
  private applyPrefill(): void {
    const params = this.route.snapshot.queryParamMap;
    const itemId = params.get('itemId');
    const warehouseId = params.get('warehouseId');
    if (warehouseId) {
      this.form.patchValue({ warehouseId });
    }
    if (itemId) {
      this.lines.at(0).patchValue({ itemId });
    }
  }

  private newLine() {
    return this.formBuilder.nonNullable.group({
      itemId: [null as string | null, Validators.required],
      beforeQuantity: [0, [Validators.required, Validators.min(0)]],
      afterQuantity: [0, [Validators.required, Validators.min(0)]],
      reasonCode: ['COUNT_VARIANCE', Validators.required],
    });
  }

  protected cancel(): void {
    this.router.navigate(['/adjustments']);
  }

  protected addLine(): void {
    this.lines.push(this.newLine());
  }

  protected removeLine(i: number): void {
    this.lines.removeAt(i);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }
    const value = this.form.getRawValue();
    if (!value.warehouseId) {
      return;
    }
    this.saving.set(true);
    this.saveError.set(null);
    this.adjustmentService
      .create(
        {
          warehouseId: value.warehouseId,
          note: value.note || null,
          lines: value.lines.map((l) => ({
            itemId: l.itemId ?? '',
            locationId: null,
            stockLotId: null,
            stockStatus: 'Available',
            beforeQuantity: Number(l.beforeQuantity),
            afterQuantity: Number(l.afterQuantity),
            reasonCode: l.reasonCode,
            valueImpact: null,
            note: null,
          })),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (r) => {
          this.toastService.success(this.translate.instant('adjustments.createdToast'));
          this.router.navigate(['/adjustments', r.id]);
        },
        error: () => {
          this.saveError.set(this.translate.instant('adjustments.createError'));
          this.saving.set(false);
        },
      });
  }
}
