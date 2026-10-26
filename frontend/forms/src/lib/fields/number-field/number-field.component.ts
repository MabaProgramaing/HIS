import { ChangeDetectionStrategy, Component, computed, forwardRef, input } from '@angular/core';
import { FormsModule, NG_VALUE_ACCESSOR } from '@angular/forms';
import type { InputNumberInputEvent } from 'primeng/inputnumber';
import { InputNumberModule } from 'primeng/inputnumber';
import { BaseFieldComponent, FieldShellComponent, describedByErrorId, nextFieldInstanceId } from '../field-core';

/**
 * A numeric field backed by PrimeNG's `p-inputnumber` -- the richer, locale/currency/decimal-aware
 * numeric component the existing system already uses everywhere a number is entered (survey: 150
 * usages / 53 files, every single one `p-inputnumber` directly, never a bare `&lt;input type=number&gt;`).
 */
@Component({
  selector: 'pf-number-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputNumberModule, FormsModule, FieldShellComponent],
  template: `
    <pf-field-shell [controlId]="id" [label]="label()" [required]="required()" [errorMessage]="errorMessage()" [errorId]="describedBy()">
      <p-inputnumber
        [inputId]="id"
        fluid
        [mode]="mode()"
        [currency]="currency()"
        [minFractionDigits]="minFractionDigits()"
        [maxFractionDigits]="maxFractionDigits()"
        [min]="min()"
        [max]="max()"
        [step]="step()"
        [prefix]="prefix()"
        [suffix]="suffix()"
        [showButtons]="showButtons()"
        [placeholder]="placeholder()"
        [disabled]="disabled()"
        [invalid]="!!errorMessage()"
        [ngModel]="value()"
        [attr.aria-describedby]="describedBy()"
        (onInput)="onNumberInput($event)"
        (onClear)="emitValue(null)"
        (onBlur)="onTouched()"
      />
    </pf-field-shell>
  `,
  styleUrl: './number-field.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => NumberFieldComponent),
      multi: true,
    },
  ],
})
export class NumberFieldComponent extends BaseFieldComponent<number | null> {
  protected readonly id = nextFieldInstanceId('pf-number-field');

  readonly placeholder = input<string>('');
  readonly mode = input<'decimal' | 'currency'>('decimal');
  readonly currency = input<string | undefined>(undefined);
  readonly minFractionDigits = input<number | undefined>(undefined);
  readonly maxFractionDigits = input<number | undefined>(undefined);
  readonly min = input<number | undefined>(undefined);
  readonly max = input<number | undefined>(undefined);
  readonly step = input<number | undefined>(undefined);
  readonly prefix = input<string | undefined>(undefined);
  readonly suffix = input<string | undefined>(undefined);
  readonly showButtons = input(false);

  protected readonly describedBy = computed(() => describedByErrorId(this.id, !!this.errorMessage()));

  protected override defaultValue(): number | null {
    return null;
  }

  protected onNumberInput(event: InputNumberInputEvent): void {
    this.emitValue(event.value);
  }
}
