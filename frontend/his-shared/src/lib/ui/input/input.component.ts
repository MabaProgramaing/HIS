import { ChangeDetectionStrategy, Component, forwardRef, input, signal } from '@angular/core';
import { ControlValueAccessor, FormsModule, NG_VALUE_ACCESSOR } from '@angular/forms';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { TextareaModule } from 'primeng/textarea';

let nextId = 0;

/** Thin wrapper over PrimeNG's pInputText/p-datepicker -- keeps the gl-input selector/API (and its own ControlValueAccessor) every page already uses. */
@Component({
  selector: 'gl-input',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, TextareaModule, DatePickerModule, FormsModule],
  template: `
    <div class="gl-input">
      @if (label()) {
        <label [for]="id" class="gl-input__label">
          {{ label() }}
          @if (required()) {
            <span class="gl-input__required" aria-hidden="true">*</span>
          }
        </label>
      }
      @if (type() === 'date') {
        <p-datepicker
          [inputId]="id"
          styleClass="gl-input__control"
          dateFormat="yy-mm-dd"
          dataType="string"
          [showIcon]="true"
          [readonlyInput]="true"
          [showButtonBar]="true"
          appendTo="body"
          [invalid]="!!errorMessage()"
          [placeholder]="placeholder()"
          [ngModel]="value()"
          [disabled]="disabled()"
          [dir]="dir()"
          fluid
          (ngModelChange)="onDateChange($event)"
          (onBlur)="onTouched()"
          (onClear)="onDateChange('')"
        />
      } @else if (multiline()) {
        <textarea
          pTextarea
          [id]="id"
          class="gl-input__control gl-input__control--multiline"
          rows="3"
          [autoResize]="true"
          [invalid]="!!errorMessage()"
          [placeholder]="placeholder()"
          [value]="value()"
          [disabled]="disabled()"
          [dir]="dir()"
          fluid
          (input)="onInput($event)"
          (blur)="onTouched()"
        ></textarea>
      } @else {
        <input
          pInputText
          [id]="id"
          class="gl-input__control"
          [invalid]="!!errorMessage()"
          [type]="type()"
          [placeholder]="placeholder()"
          [value]="value()"
          [disabled]="disabled()"
          [dir]="dir()"
          fluid
          (input)="onInput($event)"
          (blur)="onTouched()"
        />
      }
      @if (errorMessage()) {
        <span class="gl-input__error">{{ errorMessage() }}</span>
      }
    </div>
  `,
  styleUrl: './input.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => InputComponent),
      multi: true,
    },
  ],
})
export class InputComponent implements ControlValueAccessor {
  readonly id = `gl-input-${nextId++}`;

  readonly label = input<string>('');
  readonly type = input<'text' | 'email' | 'password' | 'number' | 'date' | 'time'>('text');
  readonly placeholder = input<string>('');
  readonly errorMessage = input<string | null>(null);
  readonly dir = input<'ltr' | 'rtl' | 'auto'>('auto');
  readonly required = input(false);
  /** Narrative text (a reason, a comment, a description): wraps onto new lines and grows with what is typed instead of scrolling it out of sight. */
  readonly multiline = input(false);

  protected readonly value = signal('');
  protected readonly disabled = signal(false);

  // eslint-disable-next-line @typescript-eslint/no-empty-function -- replaced by registerOnChange before first use
  private onChange: (value: string) => void = () => {};
  // eslint-disable-next-line @typescript-eslint/no-empty-function -- replaced by registerOnTouched before first use
  protected onTouched: () => void = () => {};

  writeValue(value: string): void {
    this.value.set(value ?? '');
  }

  registerOnChange(fn: (value: string) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  protected onInput(event: Event): void {
    const value = (event.target as HTMLInputElement | HTMLTextAreaElement).value;
    this.value.set(value);
    this.onChange(value);
  }

  protected onDateChange(value: string): void {
    this.value.set(value ?? '');
    this.onChange(value ?? '');
  }
}
