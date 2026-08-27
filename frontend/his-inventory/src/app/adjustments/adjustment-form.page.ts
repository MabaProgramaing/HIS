import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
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
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    ReactiveFormsModule,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="adjustment-form">
        <p-button
          severity="secondary"
          [text]="true"
          icon="pi pi-arrow-left"
          [label]="'adjustments.backToList' | translate"
          routerLink="/adjustments"
        />
        <h1>{{ 'adjustments.newButton' | translate }}</h1>

        <p-card>
          <form [formGroup]="form" (ngSubmit)="save()" class="adjustment-form__form">
            <label class="adjustment-form__field" for="adj-warehouse">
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
            <label class="adjustment-form__field">
              {{ 'adjustments.noteLabel' | translate }}
              <input pInputText formControlName="note" />
            </label>

            <div class="adjustment-form__section-title">{{ 'adjustments.lines' | translate }}</div>
            <div formArrayName="lines" class="adjustment-form__lines">
              @for (line of lines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="adjustment-form__line">
                  <label class="adjustment-form__field" [attr.for]="'adj-item-' + i">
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
                  <label class="adjustment-form__field">
                    {{ 'adjustments.before' | translate }}
                    <input pInputText type="number" formControlName="beforeQuantity" />
                  </label>
                  <label class="adjustment-form__field">
                    {{ 'adjustments.after' | translate }}
                    <input pInputText type="number" formControlName="afterQuantity" />
                  </label>
                  <label class="adjustment-form__field" [attr.for]="'adj-reason-' + i">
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

            <div class="adjustment-form__actions">
              <p-button
                type="submit"
                [loading]="saving()"
                [disabled]="form.invalid"
                [label]="'adjustments.createDraft' | translate"
              />
            </div>
          </form>
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './adjustment-form.page.scss',
})
export class AdjustmentFormPage {
  private readonly adjustmentService = inject(AdjustmentService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly itemService = inject(ItemService);
  private readonly router = inject(Router);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly saving = signal(false);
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
  }

  private newLine() {
    return this.formBuilder.nonNullable.group({
      itemId: [null as string | null, Validators.required],
      beforeQuantity: [0, [Validators.required, Validators.min(0)]],
      afterQuantity: [0, [Validators.required, Validators.min(0)]],
      reasonCode: ['COUNT_VARIANCE', Validators.required],
    });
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
          this.toastService.error(this.translate.instant('adjustments.createError'));
          this.saving.set(false);
        },
      });
  }
}
