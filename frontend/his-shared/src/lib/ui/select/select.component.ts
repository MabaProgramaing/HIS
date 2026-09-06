import { ChangeDetectionStrategy, Component, forwardRef, input, signal } from '@angular/core';
import { ControlValueAccessor, FormsModule, NG_VALUE_ACCESSOR } from '@angular/forms';
import { SelectModule } from 'primeng/select';

let nextId = 0;

/**
 * Thin wrapper over PrimeNG's p-select with the exact label/required/error markup and layout
 * `gl-input` uses -- built because dozens of pages hand-rolled a `<label><p-select /></label>`
 * next to `gl-input` fields in the same form row, and the two patterns don't share a DOM/CSS
 * shape, so labels drift out of alignment with each other row to row. Using this everywhere a
 * dropdown sits next to a `gl-input` keeps every field in a form reading as one consistent grid.
 */
@Component({
  selector: 'gl-select',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SelectModule, FormsModule],
  template: `
    <div class="gl-select">
      @if (label()) {
        <label [for]="id" class="gl-select__label">
          {{ label() }}
          @if (required()) {
            <span class="gl-select__required" aria-hidden="true">*</span>
          }
        </label>
      }
      <p-select
        [inputId]="id"
        styleClass="gl-select__control"
        [options]="options()"
        [optionLabel]="optionLabel()"
        [optionValue]="optionValue()"
        [placeholder]="placeholder()"
        [filter]="filter()"
        [filterBy]="filterBy()"
        [showClear]="showClear()"
        [invalid]="!!errorMessage()"
        [ngModel]="value()"
        [disabled]="disabled()"
        fluid
        (ngModelChange)="onSelectChange($event)"
        (onBlur)="onTouched()"
      />
      @if (errorMessage()) {
        <span class="gl-select__error">{{ errorMessage() }}</span>
      }
    </div>
  `,
  styleUrl: './select.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => SelectComponent),
      multi: true,
    },
  ],
})
export class SelectComponent implements ControlValueAccessor {
  readonly id = `gl-select-${nextId++}`;

  readonly label = input<string>('');
  readonly options = input<unknown[]>([]);
  readonly optionLabel = input<string | undefined>(undefined);
  readonly optionValue = input<string | undefined>(undefined);
  readonly placeholder = input<string>('');
  readonly errorMessage = input<string | null>(null);
  readonly required = input(false);
  readonly filter = input(false);
  readonly filterBy = input<string | undefined>(undefined);
  readonly showClear = input(false);

  protected readonly value = signal<unknown>(null);
  protected readonly disabled = signal(false);

  // eslint-disable-next-line @typescript-eslint/no-empty-function -- replaced by registerOnChange before first use
  private onChange: (value: unknown) => void = () => {};
  // eslint-disable-next-line @typescript-eslint/no-empty-function -- replaced by registerOnTouched before first use
  protected onTouched: () => void = () => {};

  writeValue(value: unknown): void {
    this.value.set(value ?? null);
  }

  registerOnChange(fn: (value: unknown) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  protected onSelectChange(value: unknown): void {
    this.value.set(value);
    this.onChange(value);
  }
}
