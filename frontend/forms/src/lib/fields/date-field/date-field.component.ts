import { ChangeDetectionStrategy, Component, computed, forwardRef, input } from '@angular/core';
import { FormsModule, NG_VALUE_ACCESSOR } from '@angular/forms';
import { DatePickerModule } from 'primeng/datepicker';
import { BaseFieldComponent, FieldShellComponent, describedByErrorId, nextFieldInstanceId } from '../field-core';

/**
 * A single date field backed by PrimeNG's `p-datepicker`, `dataType="string"` -- the control
 * value is a plain `yyyy-MM-dd` string, not a `Date` object, matching the convention
 * `his-shared`'s `gl-input type="date"` already established everywhere else in the system.
 * A date-RANGE field (`selectionMode="range"`) is a structurally different two-value shape and
 * is deliberately NOT covered here -- survey found exactly one such usage system-wide, not worth
 * building speculatively (architecture: don't build ahead of a real, repeated need).
 */
@Component({
  selector: 'pf-date-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePickerModule, FormsModule, FieldShellComponent],
  template: `
    <pf-field-shell [controlId]="id" [label]="label()" [required]="required()" [errorMessage]="errorMessage()" [errorId]="describedBy()">
      <!-- showOnFocus=false: a dialog's focus trap auto-focuses the first field on open, which
           would otherwise pop the calendar panel open and cover the rest of the form; the
           calendar icon's own onButtonClick isn't gated by showOnFocus, so click-to-open stays. -->
      <p-datepicker
        [inputId]="id"
        fluid
        dateFormat="yy-mm-dd"
        dataType="string"
        [showIcon]="true"
        [readonlyInput]="true"
        [showOnFocus]="false"
        [showButtonBar]="true"
        appendTo="body"
        [placeholder]="placeholder()"
        [minDate]="minDate()"
        [maxDate]="maxDate()"
        [disabled]="disabled()"
        [invalid]="!!errorMessage()"
        [ngModel]="value()"
        [attr.aria-describedby]="describedBy()"
        (ngModelChange)="onDateChange($event)"
        (onClear)="onDateChange('')"
        (onBlur)="onTouched()"
      />
    </pf-field-shell>
  `,
  styleUrl: './date-field.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => DateFieldComponent),
      multi: true,
    },
  ],
})
export class DateFieldComponent extends BaseFieldComponent<string | null> {
  protected readonly id = nextFieldInstanceId('pf-date-field');

  readonly placeholder = input<string>('');
  readonly minDate = input<Date | undefined>(undefined);
  readonly maxDate = input<Date | undefined>(undefined);

  protected readonly describedBy = computed(() => describedByErrorId(this.id, !!this.errorMessage()));

  protected override defaultValue(): string | null {
    return null;
  }

  protected onDateChange(value: string | null): void {
    this.emitValue(value || null);
  }
}
