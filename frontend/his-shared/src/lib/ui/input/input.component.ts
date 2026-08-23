import { ChangeDetectionStrategy, Component, forwardRef, input, signal } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { InputTextModule } from 'primeng/inputtext';

let nextId = 0;

/** Thin wrapper over PrimeNG's pInputText directive -- keeps the gl-input selector/API (and its own ControlValueAccessor) every page already uses. */
@Component({
  selector: 'gl-input',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule],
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
  readonly type = input<'text' | 'email' | 'password' | 'number'>('text');
  readonly placeholder = input<string>('');
  readonly errorMessage = input<string | null>(null);
  readonly dir = input<'ltr' | 'rtl' | 'auto'>('auto');
  readonly required = input(false);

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
    const value = (event.target as HTMLInputElement).value;
    this.value.set(value);
    this.onChange(value);
  }
}
