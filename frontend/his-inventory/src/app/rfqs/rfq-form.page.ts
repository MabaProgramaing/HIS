import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import {ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { MultiSelectModule } from 'primeng/multiselect';
import { SelectModule } from 'primeng/select';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryFormPageComponent } from '../shared/inventory-form-page.component';
import { Item, UnitOfMeasure } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Supplier } from '../suppliers/supplier.models';
import { SupplierService } from '../suppliers/supplier.service';
import { RfqService } from './rfq.service';

/** P52: create a request for quotation (Draft). */
@Component({
  selector: 'his-inventory-rfq-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    InventoryPageComponent,
    InventoryFormPageComponent,
    ReactiveFormsModule,
    ButtonModule,
    CardModule,
    InputTextModule,
    MultiSelectModule,
    SelectModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page bare>
      <his-inventory-form-page
        [title]="'rfqs.newButton' | translate"
        backLink="/rfqs"
        [backLabel]="'rfqs.backToList' | translate"
        [submitLabel]="'rfqs.createDraft' | translate"
        [saving]="saving()"
        [submitDisabled]="form.invalid"
        [error]="saveError()"
        (submitted)="save()"
        (cancelled)="cancel()"
      >
        <form [formGroup]="form" (ngSubmit)="save()" class="rfq-form__form">
            <label class="inventory-field" for="rfq-suppliers">
              {{ 'rfqs.invitedSuppliers' | translate }} <span aria-hidden="true">*</span>
              <p-multiselect
                inputId="rfq-suppliers"
                formControlName="supplierIds"
                [options]="suppliers()"
                optionLabel="name"
                optionValue="id"
                display="chip"
                [filter]="true"
                [placeholder]="'rfqs.invitedSuppliers' | translate"
              />
            </label>

            <label class="inventory-field">
              {{ 'rfqs.responseDue' | translate }}
              <input pInputText type="date" formControlName="responseDueDate" />
            </label>

            <label class="inventory-field">
              {{ 'rfqs.notes' | translate }}
              <input pInputText formControlName="notes" [placeholder]="'common.notesPlaceholder' | translate" />
            </label>

            <h2 class="inventory-section-title">{{ 'rfqs.lines' | translate }}</h2>
            <div formArrayName="lines" class="rfq-form__lines">
              @for (line of lines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="rfq-form__line">
                  <label class="inventory-field" [attr.for]="'rfq-item-' + i">
                    {{ 'common.item' | translate }}
                    <p-select
                      [inputId]="'rfq-item-' + i"
                      formControlName="itemId"
                      [options]="items()"
                      optionLabel="code"
                      optionValue="id"
                      filter="true"
                      filterBy="code,name"
                      [placeholder]="'items.list.searchPlaceholder' | translate"
                    />
                  </label>
                  <label class="inventory-field" [attr.for]="'rfq-uom-' + i">
                    {{ 'items.form.uomLabel' | translate }}
                    <p-select
                      [inputId]="'rfq-uom-' + i"
                      formControlName="uomId"
                      [options]="unitsOfMeasure()"
                      optionLabel="code"
                      optionValue="id"
                      [placeholder]="'items.form.uomLabel' | translate"
                    />
                  </label>
                  <label class="inventory-field">
                    {{ 'rfqs.quantity' | translate }}
                    <input pInputText type="number" step="0.0001" formControlName="quantity" [placeholder]="'common.quantityPlaceholder' | translate" />
                  </label>
                  <label class="inventory-field">
                    {{ 'rfqs.specNotes' | translate }}
                    <input pInputText formControlName="specNotes" />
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
                [label]="'rfqs.addLine' | translate"
                (onClick)="addLine()"
              />
            </div>

        </form>
      </his-inventory-form-page>
    </his-inventory-page>
  `,
  styleUrl: './rfqs.page.scss',
})
export class RfqFormPage {
  private readonly rfqService = inject(RfqService);
  private readonly supplierService = inject(SupplierService);
  private readonly itemService = inject(ItemService);
  private readonly router = inject(Router);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly unitsOfMeasure = signal<UnitOfMeasure[]>([]);
  protected readonly saving = signal(false);

  /** A failed save, shown in the footer beside the button that caused it rather than as a toast. */
  protected readonly saveError = signal<string | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    supplierIds: [[] as string[], Validators.required],
    responseDueDate: [''],
    notes: [''],
    lines: this.formBuilder.array([this.newLine()]),
  });

  protected get lines(): FormArray {
    return this.form.get('lines') as FormArray;
  }

  constructor() {
    this.supplierService.list().subscribe((s) => this.suppliers.set(s));
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.itemService.listUnitsOfMeasure().subscribe((uoms) => this.unitsOfMeasure.set(uoms));
  }

  private newLine() {
    return this.formBuilder.nonNullable.group({
      itemId: [null as string | null, Validators.required],
      uomId: [null as string | null, Validators.required],
      quantity: [1, [Validators.required, Validators.min(0.0001)]],
      specNotes: [''],
    });
  }

  protected addLine(): void {
    this.lines.push(this.newLine());
  }

  protected removeLine(i: number): void {
    this.lines.removeAt(i);
  }

  protected cancel(): void {
    this.router.navigate(['/rfqs']);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }
    const value = this.form.getRawValue();
    if (value.supplierIds.length === 0) {
      return;
    }

    this.saving.set(true);
    this.rfqService
      .create(
        {
          sourceRequisitionId: null,
          responseDueDate: value.responseDueDate || null,
          notes: value.notes || null,
          supplierIds: value.supplierIds,
          lines: value.lines.map((l) => ({
            itemId: l.itemId ?? '',
            uomId: l.uomId ?? '',
            quantity: Number(l.quantity),
            specNotes: l.specNotes || null,
            sourceRequisitionLineId: null,
          })),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (r) => {
          this.toastService.success(this.translate.instant('rfqs.createdToast'));
          this.router.navigate(['/rfqs', r.id]);
        },
        error: () => {
          this.saveError.set(this.translate.instant('rfqs.createError'));
          this.saving.set(false);
        },
      });
  }
}
