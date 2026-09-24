import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, FormArray, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ButtonComponent, InputComponent, SelectComponent } from '@greenland/his-shared';
import { map, startWith, switchMap } from 'rxjs';
import { TaxCode, TaxGroup } from '../tax/tax.models';

export type InvoiceDiscountType = 'Percentage' | 'FixedAmount';

export interface InvoiceLineRequest {
  itemId: string | null;
  description: string | null;
  quantity: number;
  unitPrice: number;
  discountType: InvoiceDiscountType | null;
  discountValue: number;
  taxCodeId: string | null;
  taxGroupId: string | null;
}

export interface PickerOption {
  id: string;
  label: string;
}

export type InvoiceLineForm = FormGroup<{
  itemId: FormControl<string | null>;
  description: FormControl<string>;
  quantity: FormControl<string>;
  unitPrice: FormControl<string>;
  discountType: FormControl<InvoiceDiscountType | null>;
  discountValue: FormControl<string>;
  accountId: FormControl<string | null>;
  tax: FormControl<string | null>;
}>;

const TAX_CODE_PREFIX = 'code:';
const TAX_GROUP_PREFIX = 'group:';

function itemOrDescription(group: AbstractControl): ValidationErrors | null {
  const { itemId, description } = group.value as { itemId: string | null; description: string };
  return itemId || description.trim() ? null : { itemOrDescription: true };
}

export function createInvoiceLineForm(): InvoiceLineForm {
  return new FormGroup(
    {
      itemId: new FormControl<string | null>(null),
      description: new FormControl('', { nonNullable: true, validators: Validators.maxLength(500) }),
      quantity: new FormControl('1', { nonNullable: true, validators: [Validators.required, Validators.min(0.0001)] }),
      unitPrice: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.min(0.0001)] }),
      discountType: new FormControl<InvoiceDiscountType | null>(null),
      discountValue: new FormControl('0', { nonNullable: true, validators: Validators.min(0) }),
      accountId: new FormControl<string | null>(null),
      tax: new FormControl<string | null>(null),
    },
    { validators: itemOrDescription },
  );
}

/** Maps one line's form value to the API shape, splitting the combined tax picker back into code or group. */
export function toInvoiceLineRequest(line: InvoiceLineForm['value']): InvoiceLineRequest & { accountId: string | null } {
  const tax = line.tax ?? null;
  const discountType = line.discountType ?? null;

  return {
    itemId: line.itemId ?? null,
    description: line.description?.trim() || null,
    quantity: Number(line.quantity),
    unitPrice: Number(line.unitPrice),
    discountType,
    discountValue: discountType ? Number(line.discountValue) : 0,
    accountId: line.accountId ?? null,
    taxCodeId: tax?.startsWith(TAX_CODE_PREFIX) ? tax.slice(TAX_CODE_PREFIX.length) : null,
    taxGroupId: tax?.startsWith(TAX_GROUP_PREFIX) ? tax.slice(TAX_GROUP_PREFIX.length) : null,
  };
}

interface LineEstimate {
  gross: number;
  discount: number;
  net: number;
  tax: number;
}

/**
 * Line entry for Sales and Purchase invoices: item or description, quantity, price, discount, the
 * line's own revenue/expense account and its tax code or group. The totals shown are a preview only
 * -- the server computes and stores the authoritative figures (rounded to 4 decimals per tax code).
 */
@Component({
  selector: 'his-billing-invoice-lines-editor',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, ReactiveFormsModule, ButtonComponent, InputComponent, SelectComponent],
  template: `
    <div class="lines">
      @for (line of lines().controls; track line; let i = $index) {
        <fieldset class="lines__line" [formGroup]="line">
          <legend class="lines__legend">Line {{ i + 1 }}</legend>
          <div class="lines__grid">
            <gl-select label="Item" formControlName="itemId" [options]="items()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Service (no item)" />
            <gl-input label="Description" formControlName="description" [required]="!line.controls.itemId.value" [errorMessage]="line.hasError('itemOrDescription') && line.touched ? 'Pick an item or describe the service.' : null" />
            <gl-input label="Quantity" type="number" formControlName="quantity" [required]="true" />
            <gl-input label="Unit Price" type="number" formControlName="unitPrice" [required]="true" />
            <gl-select label="Discount" formControlName="discountType" [options]="discountTypes" optionLabel="label" optionValue="id" [showClear]="true" placeholder="None" />
            @if (line.controls.discountType.value) {
              <gl-input [label]="line.controls.discountType.value === 'Percentage' ? 'Discount %' : 'Discount Amount'" type="number" formControlName="discountValue" />
            }
            <gl-select [label]="accountLabel()" formControlName="accountId" [options]="accounts()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Invoice default" />
            <gl-select label="Tax" formControlName="tax" [options]="taxOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="No tax" />
          </div>
          <div class="lines__line-footer">
            <span class="lines__line-total">
              Net {{ estimates().at(i)?.net ?? 0 | number: '1.2-2' }} &middot; Tax {{ estimates().at(i)?.tax ?? 0 | number: '1.2-2' }}
            </span>
            @if (lines().length > 1) {
              <gl-button variant="ghost" (pressed)="removeLine(i)">Remove</gl-button>
            }
          </div>
        </fieldset>
      }

      <div class="lines__actions">
        <gl-button variant="secondary" (pressed)="addLine()">Add Line</gl-button>
      </div>

      <dl class="lines__totals">
        <div><dt>Subtotal</dt><dd>{{ totals().gross | number: '1.2-2' }}</dd></div>
        <div><dt>Discount</dt><dd>{{ totals().discount | number: '1.2-2' }}</dd></div>
        <div><dt>Tax</dt><dd>{{ totals().tax | number: '1.2-2' }}</dd></div>
        <div class="lines__grand-total"><dt>Total</dt><dd>{{ totals().net + totals().tax | number: '1.2-2' }}</dd></div>
      </dl>
    </div>
  `,
  styleUrl: './invoice-lines-editor.component.scss',
})
export class InvoiceLinesEditorComponent {
  readonly lines = input.required<FormArray<InvoiceLineForm>>();
  readonly items = input<PickerOption[]>([]);
  readonly accounts = input<PickerOption[]>([]);
  readonly taxCodes = input<TaxCode[]>([]);
  readonly taxGroups = input<TaxGroup[]>([]);
  readonly accountLabel = input('Account');

  protected readonly discountTypes: { id: InvoiceDiscountType; label: string }[] = [
    { id: 'Percentage', label: 'Percentage' },
    { id: 'FixedAmount', label: 'Fixed amount' },
  ];

  protected readonly taxOptions = computed<PickerOption[]>(() => [
    ...this.taxCodes().map((c) => ({ id: `${TAX_CODE_PREFIX}${c.id}`, label: `${c.code} -- ${c.name} (${c.rate}%)` })),
    ...this.taxGroups().map((g) => ({ id: `${TAX_GROUP_PREFIX}${g.id}`, label: `${g.code} -- ${g.name} (group)` })),
  ]);

  private readonly lineValues = toSignal(
    toObservable(this.lines).pipe(switchMap((array) => array.valueChanges.pipe(startWith(array.value), map(() => array.getRawValue())))),
    { initialValue: [] },
  );

  protected readonly estimates = computed<LineEstimate[]>(() => this.lineValues().map((line) => this.estimate(line)));

  protected readonly totals = computed(() =>
    this.estimates().reduce(
      (sum, line) => ({ gross: sum.gross + line.gross, discount: sum.discount + line.discount, net: sum.net + line.net, tax: sum.tax + line.tax }),
      { gross: 0, discount: 0, net: 0, tax: 0 },
    ),
  );

  protected addLine(): void {
    this.lines().push(createInvoiceLineForm());
  }

  protected removeLine(index: number): void {
    this.lines().removeAt(index);
  }

  private estimate(line: InvoiceLineForm['value']): LineEstimate {
    const request = toInvoiceLineRequest(line);
    const gross = (request.quantity || 0) * (request.unitPrice || 0);
    const discount =
      request.discountType === 'Percentage' ? (gross * request.discountValue) / 100 : request.discountType === 'FixedAmount' ? request.discountValue : 0;
    const net = Math.max(gross - discount, 0);

    return { gross, discount, net, tax: this.estimateTax(request, net) };
  }

  private estimateTax(request: InvoiceLineRequest, net: number): number {
    if (request.taxCodeId) {
      const rate = this.taxCodes().find((c) => c.id === request.taxCodeId)?.rate ?? 0;
      return (net * rate) / 100;
    }

    const group = request.taxGroupId ? this.taxGroups().find((g) => g.id === request.taxGroupId) : undefined;

    if (!group) {
      return 0;
    }

    return [...group.members]
      .sort((a, b) => a.sortOrder - b.sortOrder)
      .reduce((runningTax, member) => runningTax + (((member.isCompound ? net + runningTax : net) * member.taxCodeRate) / 100), 0);
  }
}
