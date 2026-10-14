import { ChangeDetectionStrategy, Component, computed, effect, inject, input, model, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { FieldComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { WarehouseTransferService } from '../warehouse-transfers/warehouse-transfer.service';
import { InventoryFormDialogComponent } from './inventory-form-dialog.component';

/** The item being moved. */
export interface TransferItemTarget {
  readonly id: string;
  readonly code: string;
  readonly name: string;
}

/**
 * Moving one item between two warehouses without leaving the record.
 *
 * <p>
 * Unlike an adjustment, a transfer created here is <b>posted immediately</b> -- there is no draft
 * and no approval chain, so this dialog completes the work rather than starting it. That also means
 * it can fail for a real reason: the server checks the source actually holds what is being moved
 * and aggregates every shortfall into one message. That message goes into the dialog's own error
 * slot, because a toast behind a modal can be gone before the modal is closed, and this is exactly
 * the failure a user needs to read and then correct in the form still in front of them.
 * </p>
 *
 * <p>
 * Source and destination must differ -- enforced here so the submit button simply stays off, and
 * again by the server's validator, which is the one that counts.
 * </p>
 */
@Component({
  selector: 'his-inventory-item-transfer-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    TranslatePipe,
    SelectModule,
    InputNumberModule,
    InputTextModule,
    FieldComponent,
    InventoryFormDialogComponent,
  ],
  template: `
    <his-inventory-form-dialog
      [(visible)]="visible"
      [header]="'item360.transfer.title' | translate: { item: item()?.name ?? '' }"
      [saving]="saving()"
      [submitDisabled]="form.invalid || sameWarehouse()"
      [error]="error()"
      [submitLabel]="'item360.transfer.submit' | translate"
      (submitted)="submit()"
      (cancelled)="reset()"
    >
      <div [formGroup]="form" class="gl-field-grid">
        <gl-field
          [label]="'item360.transfer.source' | translate"
          [required]="true"
          [hint]="'item360.transfer.sourceHint' | translate"
          controlId="item-transfer-source"
        >
          <p-select
            inputId="item-transfer-source"
            formControlName="sourceWarehouseId"
            [options]="warehouses()"
            optionLabel="label"
            optionValue="value"
            [filter]="warehouses().length > 8"
            fluid
            [placeholder]="'item360.transfer.sourcePlaceholder' | translate"
          />
        </gl-field>

        <gl-field
          [label]="'item360.transfer.destination' | translate"
          [required]="true"
          [error]="sameWarehouse() ? ('item360.transfer.sameWarehouse' | translate) : null"
          controlId="item-transfer-destination"
        >
          <p-select
            inputId="item-transfer-destination"
            formControlName="destinationWarehouseId"
            [options]="warehouses()"
            optionLabel="label"
            optionValue="value"
            [filter]="warehouses().length > 8"
            fluid
            [placeholder]="'item360.transfer.destinationPlaceholder' | translate"
          />
        </gl-field>

        <gl-field [label]="'common.quantity' | translate" [required]="true" controlId="item-transfer-quantity">
          <p-inputnumber
            inputId="item-transfer-quantity"
            formControlName="quantity"
            [min]="0.0001"
            [maxFractionDigits]="4"
            [showButtons]="false"
            fluid
            [placeholder]="'item360.transfer.quantityPlaceholder' | translate"
          />
        </gl-field>

        <gl-field
          [label]="'item360.transfer.reference' | translate"
          [hint]="'item360.transfer.referenceHint' | translate"
          controlId="item-transfer-reference"
        >
          <input
            pInputText
            id="item-transfer-reference"
            formControlName="referenceNumber"
            [placeholder]="'item360.transfer.referencePlaceholder' | translate"
          />
        </gl-field>
      </div>
    </his-inventory-form-dialog>
  `,
})
export class ItemTransferDialogComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly transferService = inject(WarehouseTransferService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  readonly visible = model(false);
  readonly item = input<TransferItemTarget | null>(null);
  readonly warehouses = input<{ label: string; value: string }[]>([]);

  /** Where this item already has available stock, which is where a move almost always starts. */
  readonly defaultWarehouseId = input<string | null>(null);

  readonly transferred = output<void>();

  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    sourceWarehouseId: ['', [Validators.required]],
    destinationWarehouseId: ['', [Validators.required]],
    quantity: this.formBuilder.control<number | null>(null, [Validators.required, Validators.min(0.0001)]),
    referenceNumber: [''],
  });

  private readonly source = signal('');
  private readonly destination = signal('');

  protected readonly sameWarehouse = computed<boolean>(() => {
    const source = this.source();
    return source !== '' && source === this.destination();
  });

  constructor() {
    // The form's values are not signals, so the two that drive sameWarehouse() are mirrored into
    // signals the computed can actually track.
    this.form.controls.sourceWarehouseId.valueChanges.subscribe((value) => this.source.set(value ?? ''));
    this.form.controls.destinationWarehouseId.valueChanges.subscribe((value) => this.destination.set(value ?? ''));

    effect(() => {
      if (this.visible()) {
        this.form.controls.sourceWarehouseId.setValue(this.defaultWarehouseId() ?? '');
      }
    });
  }

  protected reset(): void {
    this.form.reset();
    this.error.set(null);
    this.saving.set(false);
  }

  protected submit(): void {
    const item = this.item();
    if (this.form.invalid || this.sameWarehouse() || !item) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);
    this.error.set(null);

    this.transferService
      .create(
        {
          sourceWarehouseId: value.sourceWarehouseId,
          destinationWarehouseId: value.destinationWarehouseId,
          referenceNumber: value.referenceNumber.trim() || null,
          lines: [{ itemId: item.id, quantity: value.quantity ?? 0 }],
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('item360.transfer.posted'));
          this.reset();
          this.visible.set(false);
          this.transferred.emit();
        },
        error: (err: { message?: string }) => {
          // Usually the aggregated shortfall from the server's on-hand check, which is the one
          // message worth reading without the dialog in the way.
          this.error.set(err?.message || this.translate.instant('item360.transfer.failed'));
          this.saving.set(false);
        },
      });
  }
}
