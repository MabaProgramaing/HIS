import type { Signal } from '@angular/core';
import type { FieldContract } from './field.contract';

/** Extends `FieldContract` for a field that fetches its own data (e.g. `autocomplete-field`) -- loading only applies where there's something to load, so it's not on the base contract every field implements. */
export interface AsyncFieldContract<TValue> extends FieldContract<TValue> {
  readonly loading: Signal<boolean>;
}
