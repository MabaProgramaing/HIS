import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, FormArray, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { AutocompleteComponent, ButtonComponent, InputComponent, SelectComponent } from '@greenland/his-shared';
import { Observable, combineLatest, map, of, startWith, switchMap } from 'rxjs';
import { DiscountRuleSet, InvoiceDiscountType } from '../discounts/discount.models';
import { TaxCode, TaxGroup } from '../tax/tax.models';

export type { InvoiceDiscountType } from '../discounts/discount.models';

/** A manual discount, or 'Rule' to apply a configured discount rule set instead. */
export type DiscountChoice = InvoiceDiscountType | 'Rule';

export interface InvoiceLineRequest {
  itemId: string | null;
  description: string | null;
  quantity: number;
  unitPrice: number;
  discountType: InvoiceDiscountType | null;
  discountValue: number;
  discountRuleSetId: string | null;
  taxCodeId: string | null;
  taxGroupId: string | null;
}

/** The invoice-wide discount -- a manual one or a picked rule set, never both. */
export interface InvoiceDiscountRequest {
  discountType: InvoiceDiscountType | null;
  discountValue: number;
  discountRuleSetId: string | null;
}

/** The price list price for an item on this document's customer and date (spec §17-18), or nulls when none applies. */
export interface SuggestedPrice {
  price: number | null;
  minimumPrice: number | null;
  priceListCode: string | null;
  source: 'Customer' | 'CustomerGroup' | null;
}

/** Looks up the suggested price for an item and quantity; the host binds the customer and date. */
export type PriceLookup = (itemId: string, quantity: number) => Observable<SuggestedPrice>;

export interface PickerOption {
  id: string;
  label: string;
}

type DiscountControls = {
  discountType: FormControl<DiscountChoice | null>;
  discountValue: FormControl<string>;
  discountRuleSet: FormControl<PickerOption | null>;
};

export type InvoiceLineForm = FormGroup<
  {
    itemId: FormControl<string | null>;
    description: FormControl<string>;
    quantity: FormControl<string>;
    unitPrice: FormControl<string>;
    accountId: FormControl<string | null>;
    tax: FormControl<string | null>;
  } & DiscountControls
>;

export type InvoiceDiscountForm = FormGroup<DiscountControls>;

const TAX_CODE_PREFIX = 'code:';
const TAX_GROUP_PREFIX = 'group:';

function itemOrDescription(group: AbstractControl): ValidationErrors | null {
  const { itemId, description } = group.value as { itemId: string | null; description: string };
  return itemId || description.trim() ? null : { itemOrDescription: true };
}

function ruleChosen(group: AbstractControl): ValidationErrors | null {
  const { discountType, discountRuleSet } = group.value as { discountType: DiscountChoice | null; discountRuleSet: PickerOption | null };
  return discountType === 'Rule' && !discountRuleSet ? { discountRuleRequired: true } : null;
}

function discountControls(): DiscountControls {
  return {
    discountType: new FormControl<DiscountChoice | null>(null),
    discountValue: new FormControl('0', { nonNullable: true, validators: Validators.min(0) }),
    discountRuleSet: new FormControl<PickerOption | null>(null),
  };
}

export function createInvoiceLineForm(): InvoiceLineForm {
  return new FormGroup(
    {
      itemId: new FormControl<string | null>(null),
      description: new FormControl('', { nonNullable: true, validators: Validators.maxLength(500) }),
      quantity: new FormControl('1', { nonNullable: true, validators: [Validators.required, Validators.min(0.0001)] }),
      unitPrice: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.min(0.0001)] }),
      accountId: new FormControl<string | null>(null),
      tax: new FormControl<string | null>(null),
      ...discountControls(),
    },
    { validators: [itemOrDescription, ruleChosen] },
  );
}

export function createInvoiceDiscountForm(): InvoiceDiscountForm {
  return new FormGroup(discountControls(), { validators: ruleChosen });
}

function toDiscountRequest(value: Partial<{ discountType: DiscountChoice | null; discountValue: string; discountRuleSet: PickerOption | null }>): InvoiceDiscountRequest {
  const choice = value.discountType ?? null;

  if (choice === 'Rule') {
    return { discountType: null, discountValue: 0, discountRuleSetId: value.discountRuleSet?.id ?? null };
  }

  return { discountType: choice, discountValue: choice ? Number(value.discountValue) : 0, discountRuleSetId: null };
}

export function toInvoiceDiscountRequest(value: InvoiceDiscountForm['value']): InvoiceDiscountRequest {
  return toDiscountRequest(value);
}

/** Maps one line's form value to the API shape, splitting the combined tax picker back into code or group. */
export function toInvoiceLineRequest(line: InvoiceLineForm['value']): InvoiceLineRequest & { accountId: string | null } {
  const tax = line.tax ?? null;

  return {
    itemId: line.itemId ?? null,
    description: line.description?.trim() || null,
    quantity: Number(line.quantity),
    unitPrice: Number(line.unitPrice),
    ...toDiscountRequest(line),
    accountId: line.accountId ?? null,
    taxCodeId: tax?.startsWith(TAX_CODE_PREFIX) ? tax.slice(TAX_CODE_PREFIX.length) : null,
    taxGroupId: tax?.startsWith(TAX_GROUP_PREFIX) ? tax.slice(TAX_GROUP_PREFIX.length) : null,
  };
}

/** Picker options for the discount rule sets an invoice may use -- load them already narrowed to the invoice's party and date. */
export function toDiscountRuleSetOptions(sets: DiscountRuleSet[]): PickerOption[] {
  return sets.map((s) => ({ id: s.id, label: `${s.code} -- ${s.nameEn}${s.application === 'Automatic' ? ' (automatic)' : ''}` }));
}

interface LineEstimate {
  gross: number;
  discount: number;
  net: number;
  tax: number;
}

/**
 * Line entry for Sales and Purchase invoices: item or description, quantity, price, the line's discount
 * (a manual percentage/amount, or a configured discount rule picked by auto-complete), its own
 * revenue/expense account and its tax code or group -- plus, when the host passes one, the invoice-wide
 * discount. The totals shown are a preview of manual discounts only, in the default order (line, then
 * invoice; tax after discount): picked rules and automatic discounts are resolved by the server's Discount
 * Engine under the configured calculation order when the draft is saved, and the saved invoice shows each stage.
 */
@Component({
  selector: 'his-billing-invoice-lines-editor',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, ReactiveFormsModule, AutocompleteComponent, ButtonComponent, InputComponent, SelectComponent],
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
            <gl-select label="Discount" formControlName="discountType" [options]="discountChoices" optionLabel="label" optionValue="id" [showClear]="true" placeholder="None" />
            @if (line.controls.discountType.value === 'Rule') {
              <gl-autocomplete
                label="Discount Rule"
                formControlName="discountRuleSet"
                [suggestions]="ruleSuggestions()"
                optionLabel="label"
                [dropdown]="true"
                [minQueryLength]="0"
                [required]="true"
                placeholder="Search discounts..."
                [hint]="discountRuleSets().length === 0 ? 'No discounts apply to this invoice.' : null"
                [errorMessage]="line.hasError('discountRuleRequired') && line.touched ? 'Pick a discount rule.' : null"
                (queryChange)="ruleQuery.set($event)"
              />
            } @else if (line.controls.discountType.value) {
              <gl-input [label]="line.controls.discountType.value === 'Percentage' ? 'Discount %' : 'Discount Amount'" type="number" formControlName="discountValue" />
            }
            <gl-select [label]="accountLabel()" formControlName="accountId" [options]="accounts()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="Invoice default" />
            <gl-select label="Tax" formControlName="tax" [options]="taxOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" placeholder="No tax" />
          </div>
          <div class="lines__line-footer">
            <span class="lines__line-total">
              Net {{ estimates().at(i)?.net ?? 0 | number: '1.2-2' }} &middot; Tax {{ estimates().at(i)?.tax ?? 0 | number: '1.2-2' }}
              @if (suggestions().get(line); as suggestion) {
                @if (suggestion.price !== null) {
                  &middot; price list {{ suggestion.priceListCode }}: {{ suggestion.price | number: '1.2-4' }}
                  @if (isOverridden(line, suggestion)) {
                    (overridden)
                  }
                }
              }
              @if (line.controls.discountType.value === 'Rule') {
                &middot; discount rule applied on save
              }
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

      @if (invoiceDiscount(); as header) {
        <fieldset class="lines__line" [formGroup]="header">
          <legend class="lines__legend">Invoice Discount</legend>
          <div class="lines__grid">
            <gl-select label="Invoice Discount" formControlName="discountType" [options]="discountChoices" optionLabel="label" optionValue="id" [showClear]="true" placeholder="None" />
            @if (header.controls.discountType.value === 'Rule') {
              <gl-autocomplete
                label="Discount Rule"
                formControlName="discountRuleSet"
                [suggestions]="ruleSuggestions()"
                optionLabel="label"
                [dropdown]="true"
                [minQueryLength]="0"
                [required]="true"
                placeholder="Search discounts..."
                [errorMessage]="header.hasError('discountRuleRequired') && header.touched ? 'Pick a discount rule.' : null"
                (queryChange)="ruleQuery.set($event)"
              />
            } @else if (header.controls.discountType.value) {
              <gl-input [label]="header.controls.discountType.value === 'Percentage' ? 'Discount %' : 'Discount Amount'" type="number" formControlName="discountValue" />
            }
          </div>
        </fieldset>
      }

      <dl class="lines__totals">
        <div><dt>Subtotal</dt><dd>{{ totals().gross | number: '1.2-2' }}</dd></div>
        <div><dt>Discount</dt><dd>{{ totals().discount | number: '1.2-2' }}</dd></div>
        <div><dt>Tax</dt><dd>{{ totals().tax | number: '1.2-2' }}</dd></div>
        <div class="lines__grand-total"><dt>Total</dt><dd>{{ totals().net + totals().tax | number: '1.2-2' }}</dd></div>
      </dl>
      @if (hasAutomaticDiscounts()) {
        <p class="lines__note">Automatic discounts for this party and date (and any picked rule) are applied when the draft is saved.</p>
      }
    </div>
  `,
  styleUrl: './invoice-lines-editor.component.scss',
})
export class InvoiceLinesEditorComponent {
  readonly lines = input.required<FormArray<InvoiceLineForm>>();
  readonly invoiceDiscount = input<InvoiceDiscountForm | null>(null);
  readonly items = input<PickerOption[]>([]);
  readonly accounts = input<PickerOption[]>([]);
  readonly taxCodes = input<TaxCode[]>([]);
  readonly taxGroups = input<TaxGroup[]>([]);
  /** The discount rule sets this invoice may use, already narrowed to its party and date by the host. */
  readonly discountRuleSets = input<DiscountRuleSet[]>([]);
  readonly accountLabel = input('Account');
  /** When given, picking an item (or changing its quantity) fills the unit price from the applicable price list --
   * a suggestion only: a price the user typed is never replaced. */
  readonly priceLookup = input<PriceLookup | null>(null);

  protected readonly suggestions = signal(new Map<InvoiceLineForm, SuggestedPrice>());
  private lookedUp = new WeakMap<InvoiceLineForm, string>();

  protected readonly discountChoices: { id: DiscountChoice; label: string }[] = [
    { id: 'Percentage', label: 'Percentage' },
    { id: 'FixedAmount', label: 'Fixed amount' },
    { id: 'Rule', label: 'Discount rule' },
  ];

  protected readonly ruleQuery = signal('');

  private readonly ruleOptions = computed(() => toDiscountRuleSetOptions(this.discountRuleSets()));

  protected readonly ruleSuggestions = computed(() => {
    const query = this.ruleQuery().trim().toLowerCase();
    return query ? this.ruleOptions().filter((o) => o.label.toLowerCase().includes(query)) : this.ruleOptions();
  });

  protected readonly hasAutomaticDiscounts = computed(() => this.discountRuleSets().some((s) => s.application === 'Automatic'));

  protected readonly taxOptions = computed<PickerOption[]>(() => [
    ...this.taxCodes().map((c) => ({ id: `${TAX_CODE_PREFIX}${c.id}`, label: `${c.code} -- ${c.name} (${c.rate}%)` })),
    ...this.taxGroups().map((g) => ({ id: `${TAX_GROUP_PREFIX}${g.id}`, label: `${g.code} -- ${g.name} (group)` })),
  ]);

  private readonly lineValues = toSignal(
    toObservable(this.lines).pipe(switchMap((array) => array.valueChanges.pipe(startWith(array.value), map(() => array.getRawValue())))),
    { initialValue: [] },
  );

  private readonly headerValue = toSignal(
    toObservable(this.invoiceDiscount).pipe(
      switchMap((group) => (group ? group.valueChanges.pipe(startWith(group.value), map(() => group.getRawValue())) : of(null))),
    ),
    { initialValue: null },
  );

  protected readonly estimates = computed<LineEstimate[]>(() => {
    const lines = this.lineValues().map((line) => toInvoiceLineRequest(line));
    const afterLine = lines.map((line) => this.lineNet(line));
    const shares = this.invoiceDiscountShares(afterLine.map((l) => l.net));

    return lines.map((line, i) => {
      const net = Math.max(afterLine[i].net - shares[i], 0);
      return { gross: afterLine[i].gross, discount: afterLine[i].gross - net, net, tax: this.estimateTax(line, net) };
    });
  });

  protected readonly totals = computed(() =>
    this.estimates().reduce(
      (sum, line) => ({ gross: sum.gross + line.gross, discount: sum.discount + line.discount, net: sum.net + line.net, tax: sum.tax + line.tax }),
      { gross: 0, discount: 0, net: 0, tax: 0 },
    ),
  );

  constructor() {
    combineLatest([
      toObservable(this.lines).pipe(switchMap((array) => array.valueChanges.pipe(startWith(null), map(() => array.controls)))),
      toObservable(this.priceLookup),
    ])
      .pipe(takeUntilDestroyed())
      .subscribe(([controls, lookup]) => this.suggestPrices(controls, lookup));
  }

  protected isOverridden(line: InvoiceLineForm, suggestion: SuggestedPrice): boolean {
    return suggestion.price !== null && line.controls.unitPrice.value !== '' && Number(line.controls.unitPrice.value) !== suggestion.price;
  }

  private lastLookup: PriceLookup | null = null;

  private suggestPrices(controls: InvoiceLineForm[], lookup: PriceLookup | null): void {
    if (lookup !== this.lastLookup) {
      // A different customer or date can mean a different list, so every line is looked up again.
      this.lastLookup = lookup;
      this.lookedUp = new WeakMap();
    }

    if (!lookup) {
      return;
    }

    for (const line of controls) {
      const itemId = line.controls.itemId.value;
      const quantity = Number(line.controls.quantity.value);

      if (!itemId || !(quantity > 0)) {
        continue;
      }

      const key = `${itemId}|${quantity}`;

      if (this.lookedUp.get(line) === key) {
        continue;
      }

      this.lookedUp.set(line, key);
      lookup(itemId, quantity).subscribe((suggestion) => {
        const previous = this.suggestions().get(line);
        const current = line.controls.unitPrice.value;
        const untouched = current === '' || (previous?.price != null && Number(current) === previous.price);

        if (suggestion.price !== null && untouched) {
          line.controls.unitPrice.setValue(String(suggestion.price));
        }

        this.suggestions.update((entries) => new Map(entries).set(line, suggestion));
      });
    }
  }

  protected addLine(): void {
    this.lines().push(createInvoiceLineForm());
  }

  protected removeLine(index: number): void {
    this.lines().removeAt(index);
  }

  private lineNet(request: InvoiceLineRequest): { gross: number; net: number } {
    const gross = (request.quantity || 0) * (request.unitPrice || 0);
    const discount =
      request.discountType === 'Percentage' ? (gross * request.discountValue) / 100 : request.discountType === 'FixedAmount' ? request.discountValue : 0;

    return { gross, net: Math.max(gross - discount, 0) };
  }

  /** A manual invoice discount shared in proportion to each line's amount, as the server shares it. */
  private invoiceDiscountShares(nets: number[]): number[] {
    const header = this.headerValue();
    const request = header ? toInvoiceDiscountRequest(header) : null;
    const total = nets.reduce((sum, net) => sum + net, 0);

    if (!request?.discountType || total <= 0) {
      return nets.map(() => 0);
    }

    const discount = request.discountType === 'Percentage' ? (total * request.discountValue) / 100 : request.discountValue;
    return nets.map((net) => (Math.min(discount, total) * net) / total);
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
