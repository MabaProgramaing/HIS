import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, FormArray, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { AutocompleteComponent, ButtonComponent, InputComponent, SelectComponent } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable, map, of, pairwise, startWith, switchMap } from 'rxjs';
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
export function toDiscountRuleSetOptions(sets: DiscountRuleSet[], automaticLabel = 'automatic'): PickerOption[] {
  return sets.map((s) => ({ id: s.id, label: `${s.code} -- ${s.nameEn}${s.application === 'Automatic' ? ` (${automaticLabel})` : ''}` }));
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
  imports: [DecimalPipe, ReactiveFormsModule, TranslatePipe, AutocompleteComponent, ButtonComponent, InputComponent, SelectComponent],
  template: `
    <div class="lines">
      @for (line of lines().controls; track line; let i = $index) {
        <fieldset class="lines__line" [formGroup]="line">
          <legend class="lines__legend">{{ 'shared.invoiceLines.line' | translate: { number: i + 1 } }}</legend>
          <div class="lines__grid">
            <gl-select [label]="'shared.invoiceLines.item' | translate" formControlName="itemId" [options]="items()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'shared.invoiceLines.serviceNoItem' | translate" />
            <gl-input [label]="'common.description' | translate" formControlName="description" [required]="!line.controls.itemId.value" [errorMessage]="line.hasError('itemOrDescription') && line.touched ? ('shared.invoiceLines.itemOrDescriptionError' | translate) : null" />
            <gl-input [label]="'shared.invoiceLines.quantity' | translate" type="number" formControlName="quantity" [required]="true" />
            <gl-input [label]="'shared.invoiceLines.unitPrice' | translate" type="number" formControlName="unitPrice" [required]="true" />
            <gl-select [label]="'shared.invoiceLines.discount' | translate" formControlName="discountType" [options]="discountChoices()" optionLabel="label" optionValue="id" [showClear]="true" [placeholder]="'common.none' | translate" />
            @if (line.controls.discountType.value === 'Rule') {
              <gl-autocomplete
                [label]="'shared.invoiceLines.discountRule' | translate"
                formControlName="discountRuleSet"
                [suggestions]="ruleSuggestions()"
                optionLabel="label"
                [dropdown]="true"
                [minQueryLength]="0"
                [required]="true"
                [placeholder]="'shared.invoiceLines.searchDiscounts' | translate"
                [hint]="discountRuleSets().length === 0 ? ('shared.invoiceLines.noDiscountsApply' | translate) : null"
                [errorMessage]="line.hasError('discountRuleRequired') && line.touched ? ('shared.invoiceLines.pickDiscountRule' | translate) : null"
                (queryChange)="ruleQuery.set($event)"
              />
            } @else if (line.controls.discountType.value) {
              <gl-input [label]="(line.controls.discountType.value === 'Percentage' ? 'shared.invoiceLines.discountPercent' : 'shared.invoiceLines.discountAmount') | translate" type="number" formControlName="discountValue" />
            }
            <gl-select [label]="accountLabel() ?? ('common.account' | translate)" formControlName="accountId" [options]="accounts()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'shared.invoiceLines.invoiceDefault' | translate" />
            <gl-select [label]="'shared.invoiceLines.tax' | translate" formControlName="tax" [options]="taxOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [showClear]="true" [placeholder]="'shared.invoiceLines.noTax' | translate" />
          </div>
          <div class="lines__line-footer">
            <span class="lines__line-total">
              {{ 'shared.invoiceLines.net' | translate }} {{ estimates().at(i)?.net ?? 0 | number: '1.2-2' }} &middot; {{ 'shared.invoiceLines.tax' | translate }} {{ estimates().at(i)?.tax ?? 0 | number: '1.2-2' }}
              @if (line.controls.discountType.value === 'Rule') {
                &middot; {{ 'shared.invoiceLines.ruleAppliedOnSave' | translate }}
              }
            </span>
            @if (lines().length > 1) {
              <gl-button variant="ghost" (pressed)="removeLine(i)">{{ 'common.remove' | translate }}</gl-button>
            }
          </div>
        </fieldset>
      }

      <div class="lines__actions">
        <gl-button variant="secondary" (pressed)="addLine()">{{ 'shared.invoiceLines.addLine' | translate }}</gl-button>
      </div>

      @if (invoiceDiscount(); as header) {
        <fieldset class="lines__line" [formGroup]="header">
          <legend class="lines__legend">{{ 'shared.invoiceLines.invoiceDiscount' | translate }}</legend>
          <div class="lines__grid">
            <gl-select [label]="'shared.invoiceLines.invoiceDiscount' | translate" formControlName="discountType" [options]="discountChoices()" optionLabel="label" optionValue="id" [showClear]="true" [placeholder]="'common.none' | translate" />
            @if (header.controls.discountType.value === 'Rule') {
              <gl-autocomplete
                [label]="'shared.invoiceLines.discountRule' | translate"
                formControlName="discountRuleSet"
                [suggestions]="ruleSuggestions()"
                optionLabel="label"
                [dropdown]="true"
                [minQueryLength]="0"
                [required]="true"
                [placeholder]="'shared.invoiceLines.searchDiscounts' | translate"
                [errorMessage]="header.hasError('discountRuleRequired') && header.touched ? ('shared.invoiceLines.pickDiscountRule' | translate) : null"
                (queryChange)="ruleQuery.set($event)"
              />
            } @else if (header.controls.discountType.value) {
              <gl-input [label]="(header.controls.discountType.value === 'Percentage' ? 'shared.invoiceLines.discountPercent' : 'shared.invoiceLines.discountAmount') | translate" type="number" formControlName="discountValue" />
            }
          </div>
        </fieldset>
      }

      <dl class="lines__totals">
        <div><dt>{{ 'shared.invoiceLines.subtotal' | translate }}</dt><dd>{{ totals().gross | number: '1.2-2' }}</dd></div>
        <div><dt>{{ 'shared.invoiceLines.discount' | translate }}</dt><dd>{{ totals().discount | number: '1.2-2' }}</dd></div>
        <div><dt>{{ 'shared.invoiceLines.tax' | translate }}</dt><dd>{{ totals().tax | number: '1.2-2' }}</dd></div>
        <div class="lines__grand-total"><dt>{{ 'common.total' | translate }}</dt><dd>{{ totals().net + totals().tax | number: '1.2-2' }}</dd></div>
      </dl>
      @if (hasAutomaticDiscounts()) {
        <p class="lines__note">{{ 'shared.invoiceLines.automaticDiscountsNote' | translate }}</p>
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
  /** The account picker's label, already translated by the host; null shows the generic "Account". */
  readonly accountLabel = input<string | null>(null);
  /** Looks an item's price up (e.g. from the chosen price list); picking an item then fills its unit price. Null: no lookup. */
  readonly priceLookup = input<((itemId: string, quantity: number) => Observable<number | null>) | null>(null);

  private readonly translate = inject(TranslateService);

  constructor() {
    // When a line's item changes, ask the host for its price and fill the unit price in -- still editable by hand.
    toObservable(this.lines)
      .pipe(
        switchMap((array) =>
          array.valueChanges.pipe(
            startWith(array.getRawValue()),
            map(() => array.getRawValue().map((l) => l.itemId)),
            pairwise(),
            map(([before, after]) => after.map((itemId, i) => (itemId && itemId !== before[i] ? { index: i, itemId } : null)).filter((c) => c !== null)),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((changes) => {
        const lookup = this.priceLookup();

        if (!lookup) {
          return;
        }

        for (const change of changes) {
          const line = this.lines().at(change!.index);
          const quantity = Number(line.controls.quantity.value) || 1;
          lookup(change!.itemId, quantity).subscribe((price) => {
            if (price !== null && line.controls.itemId.value === change!.itemId) {
              line.controls.unitPrice.setValue(String(price));
            }
          });
        }
      });
  }

  protected readonly discountChoices = computed<{ id: DiscountChoice; label: string }[]>(() => {
    this.translate.currentLang();
    return [
      { id: 'Percentage', label: this.translate.instant('shared.invoiceLines.discountChoices.Percentage') },
      { id: 'FixedAmount', label: this.translate.instant('shared.invoiceLines.discountChoices.FixedAmount') },
      { id: 'Rule', label: this.translate.instant('shared.invoiceLines.discountChoices.Rule') },
    ];
  });

  protected readonly ruleQuery = signal('');

  private readonly ruleOptions = computed(() => {
    this.translate.currentLang();
    return toDiscountRuleSetOptions(this.discountRuleSets(), this.translate.instant('shared.invoiceLines.automatic'));
  });

  protected readonly ruleSuggestions = computed(() => {
    const query = this.ruleQuery().trim().toLowerCase();
    return query ? this.ruleOptions().filter((o) => o.label.toLowerCase().includes(query)) : this.ruleOptions();
  });

  protected readonly hasAutomaticDiscounts = computed(() => this.discountRuleSets().some((s) => s.application === 'Automatic'));

  protected readonly taxOptions = computed<PickerOption[]>(() => {
    this.translate.currentLang();
    const group = this.translate.instant('shared.invoiceLines.group');
    return [
      ...this.taxCodes().map((c) => ({ id: `${TAX_CODE_PREFIX}${c.id}`, label: `${c.code} -- ${c.name} (${c.rate}%)` })),
      ...this.taxGroups().map((g) => ({ id: `${TAX_GROUP_PREFIX}${g.id}`, label: `${g.code} -- ${g.name} (${group})` })),
    ];
  });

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
