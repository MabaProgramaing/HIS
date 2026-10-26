import type { Signal } from '@angular/core';

/**
 * What every field must expose so a host -- a hand-written page today, or the Dynamic Form Engine
 * from Phase 2 onward -- can read and drive its presentation state without knowing the field's
 * concrete type. Structural, not a base class a field is required to extend (see
 * `fields/field-core/reactive-forms-integration` for the one this library's own fields use).
 */
export interface FieldContract<TValue> {
  readonly value: Signal<TValue>;
  readonly disabled: Signal<boolean>;
  readonly label: Signal<string>;
  readonly required: Signal<boolean>;
  readonly errorMessage: Signal<string | null>;
}
