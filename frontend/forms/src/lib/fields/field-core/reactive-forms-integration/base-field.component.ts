import { Directive, input, signal, type Signal } from '@angular/core';
import type { ControlValueAccessor } from '@angular/forms';
import type { FieldContract } from '../../../contracts/field';

/**
 * Shared ControlValueAccessor plumbing and the common `label`/`required`/`errorMessage` inputs
 * every concrete field would otherwise hand-roll -- the field-level equivalent of the problem
 * `gl-input`/`gl-select` solved at the page level (dozens of pages had each hand-rolled the same
 * `<label><p-select /></label>` markup). A concrete field extends this, adds its own template and
 * any extra inputs it needs, and overrides `defaultValue()` only if `null`/`''`-style isn't right
 * for it.
 *
 * Not `@Component` itself -- there is nothing to render here, only state and CVA wiring that a
 * concrete field's own `@Component` class inherits. `@Directive()` with no selector keeps it a
 * legal base class under Angular's compiler without pretending it's independently usable.
 */
@Directive()
export abstract class BaseFieldComponent<TValue> implements ControlValueAccessor, FieldContract<TValue> {
  readonly label = input<string>('');
  readonly required = input(false);
  readonly errorMessage = input<string | null>(null);

  private readonly internalValue = signal<TValue>(this.defaultValue());
  private readonly internalDisabled = signal(false);

  readonly value: Signal<TValue> = this.internalValue;
  readonly disabled: Signal<boolean> = this.internalDisabled;

  // eslint-disable-next-line @typescript-eslint/no-empty-function -- replaced by registerOnChange before first use
  private onChange: (value: TValue) => void = () => {};
  // eslint-disable-next-line @typescript-eslint/no-empty-function -- replaced by registerOnTouched before first use
  protected onTouched: () => void = () => {};

  /** The value a field starts at and resets to when the control writes `null`/`undefined`. */
  protected abstract defaultValue(): TValue;

  writeValue(value: TValue): void {
    this.internalValue.set(value ?? this.defaultValue());
  }

  registerOnChange(fn: (value: TValue) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.internalDisabled.set(isDisabled);
  }

  /** A concrete field calls this from its own DOM event handler to both update and propagate a new value. */
  protected emitValue(value: TValue): void {
    this.internalValue.set(value);
    this.onChange(value);
  }
}
