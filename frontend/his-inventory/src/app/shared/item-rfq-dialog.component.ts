import { ChangeDetectionStrategy, Component, inject, input, model, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { FieldComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { DatePickerModule } from 'primeng/datepicker';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MultiSelectModule } from 'primeng/multiselect';
import { switchMap } from 'rxjs';
import { RfqService } from '../rfqs/rfq.service';
import { InventoryFormDialogComponent } from './inventory-form-dialog.component';

/** The item being put out to quote. */
export interface RfqItemTarget {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  /** The RFQ line's unit; required by the server and taken from the item rather than asked for. */
  readonly baseUomId: string;
}

/**
 * Putting one item out to quote, in place.
 *
 * <p>
 * <b>What this deliberately does not do:</b> replace the procurement wizard. That wizard is five
 * genuine steps -- lines, suppliers, send, compare, award -- and the last two cannot happen now,
 * because they need quotes that suppliers have not sent yet. Trying to squeeze them into a modal
 * would produce a worse version of a screen that already works.
 * </p>
 *
 * <p>
 * What the wizard's first two steps amount to, for a single item, is: how much, and who to ask.
 * That is this dialog, and it finishes the part of the job that can be finished -- the request is
 * created and sent before the dialog closes. The comparison happens days later when replies arrive,
 * on the wizard, which is where it belongs. So there is no navigation here, not even afterwards:
 * sending somebody to a comparison screen with nothing to compare would be its own small lie.
 * </p>
 *
 * <p>
 * At least one supplier is required, and not merely as a nicety: the domain throws on `send` unless
 * the request carries both a line and an invitation, so an RFQ with no supplier would be created
 * and then fail to go out, leaving a draft nobody asked for.
 * </p>
 */
@Component({
  selector: 'his-inventory-item-rfq-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    TranslatePipe,
    MultiSelectModule,
    InputNumberModule,
    InputTextModule,
    DatePickerModule,
    FieldComponent,
    InventoryFormDialogComponent,
  ],
  template: `
    <his-inventory-form-dialog
      [(visible)]="visible"
      [header]="'item360.rfq.title' | translate: { item: item()?.name ?? '' }"
      [saving]="saving()"
      [submitDisabled]="form.invalid"
      [error]="error()"
      [submitLabel]="'item360.rfq.submit' | translate"
      (submitted)="submit()"
      (cancelled)="reset()"
    >
      <div [formGroup]="form" class="gl-field-grid">
        <gl-field [label]="'common.quantity' | translate" [required]="true" [hint]="quantityHint()" controlId="item-rfq-quantity">
          <p-inputnumber
            inputId="item-rfq-quantity"
            formControlName="quantity"
            [min]="0.0001"
            [maxFractionDigits]="4"
            [showButtons]="false"
            fluid
            [placeholder]="'item360.rfq.quantityPlaceholder' | translate"
          />
        </gl-field>

        <gl-field
          [label]="'item360.rfq.dueDate' | translate"
          [hint]="'item360.rfq.dueDateHint' | translate"
          controlId="item-rfq-due"
        >
          <p-datepicker
            inputId="item-rfq-due"
            formControlName="responseDueDate"
            dateFormat="yy-mm-dd"
            dataType="string"
            [showIcon]="true"
            [minDate]="today"
            appendTo="body"
            fluid
            [placeholder]="'item360.rfq.dueDatePlaceholder' | translate"
          />
        </gl-field>

        <gl-field
          [label]="'item360.rfq.suppliers' | translate"
          [required]="true"
          [hint]="suppliers().length === 0 ? ('item360.rfq.noSuppliers' | translate) : ('item360.rfq.suppliersHint' | translate)"
          controlId="item-rfq-suppliers"
        >
          <p-multiselect
            inputId="item-rfq-suppliers"
            formControlName="supplierIds"
            [options]="suppliers()"
            optionLabel="label"
            optionValue="value"
            [filter]="suppliers().length > 8"
            display="chip"
            fluid
            [placeholder]="'item360.rfq.suppliersPlaceholder' | translate"
          />
        </gl-field>

        <gl-field [label]="'item360.rfq.notes' | translate" [hint]="'item360.rfq.notesHint' | translate" controlId="item-rfq-notes">
          <input
            pInputText
            id="item-rfq-notes"
            formControlName="notes"
            [placeholder]="'item360.rfq.notesPlaceholder' | translate"
          />
        </gl-field>
      </div>
    </his-inventory-form-dialog>
  `,
})
export class ItemRfqDialogComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly rfqService = inject(RfqService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  readonly visible = model(false);
  readonly item = input<RfqItemTarget | null>(null);
  readonly suppliers = input<{ label: string; value: string }[]>([]);

  /** The base unit's code, for the quantity hint -- so "500" is not an ambiguous number. */
  readonly uomCode = input<string | null>(null);

  readonly sent = output<void>();

  protected readonly today = new Date();
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    quantity: this.formBuilder.control<number | null>(null, [Validators.required, Validators.min(0.0001)]),
    responseDueDate: this.formBuilder.control<string | null>(null),
    supplierIds: this.formBuilder.nonNullable.control<string[]>([], [Validators.required, Validators.minLength(1)]),
    notes: [''],
  });

  protected quantityHint(): string | null {
    const code = this.uomCode();
    return code ? this.translate.instant('item360.rfq.quantityHint', { uom: code }) : null;
  }

  protected reset(): void {
    this.form.reset({ supplierIds: [], notes: '' });
    this.error.set(null);
    this.saving.set(false);
  }

  protected submit(): void {
    const item = this.item();
    const value = this.form.getRawValue();
    if (this.form.invalid || !item || value.supplierIds.length === 0) {
      return;
    }

    this.saving.set(true);
    this.error.set(null);

    // Create then send, as one action. A created-but-unsent RFQ is a draft nobody asked for, and
    // the point of pressing this button is that suppliers get asked.
    this.rfqService
      .create(
        {
          sourceRequisitionId: null,
          responseDueDate: value.responseDueDate,
          notes: value.notes.trim() || null,
          lines: [{ itemId: item.id, quantity: value.quantity ?? 0, uomId: item.baseUomId, specNotes: null, sourceRequisitionLineId: null }],
          supplierIds: value.supplierIds,
        },
        crypto.randomUUID(),
      )
      .pipe(switchMap(({ id }) => this.rfqService.send(id)))
      .subscribe({
        next: () => {
          this.toastService.success(
            this.translate.instant('item360.rfq.sent', { count: value.supplierIds.length }),
          );
          this.reset();
          this.visible.set(false);
          this.sent.emit();
        },
        error: (err: { message?: string }) => {
          this.error.set(err?.message || this.translate.instant('item360.rfq.failed'));
          this.saving.set(false);
        },
      });
  }
}
