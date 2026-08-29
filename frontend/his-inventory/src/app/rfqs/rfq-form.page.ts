import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { MultiSelectModule } from 'primeng/multiselect';
import { SelectModule } from 'primeng/select';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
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
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    ReactiveFormsModule,
    ButtonModule,
    CardModule,
    InputTextModule,
    MultiSelectModule,
    SelectModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="rfq-form">
        <p-button
          severity="secondary"
          [text]="true"
          icon="pi pi-arrow-left"
          [label]="'rfqs.backToList' | translate"
          routerLink="/rfqs"
        />
        <h1>{{ 'rfqs.newButton' | translate }}</h1>

        <p-card>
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
              <input pInputText formControlName="notes" />
            </label>

            <div class="rfq-form__section-title">{{ 'rfqs.lines' | translate }}</div>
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
                    <input pInputText type="number" step="0.0001" formControlName="quantity" />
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

            <div class="rfq-form__actions">
              <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" [label]="'rfqs.createDraft' | translate" />
            </div>
          </form>
        </p-card>
      </div>
    </gl-app-shell-layout>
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
          this.toastService.error(this.translate.instant('rfqs.createError'));
          this.saving.set(false);
        },
      });
  }
}
