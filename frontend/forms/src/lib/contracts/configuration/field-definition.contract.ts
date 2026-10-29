import type { AsyncValidatorFn, ValidatorFn } from '@angular/forms';

/**
 * One field's configuration inside a `FormDefinition`. `fieldType` is a registry lookup key
 * ('text', 'autocomplete', ...), not the component itself -- the engine resolves it through
 * `FieldRegistryService` so a form definition never imports a concrete field component.
 */
export interface FieldDefinition {
  readonly key: string;
  readonly fieldType: string;
  readonly label?: string;
  readonly required?: boolean;
  readonly placeholder?: string;
  /** Grid columns out of 12 this field spans. Omitted, a textarea takes a full row and any other field flows by the form's width (one, two or three per row). */
  readonly colSpan?: number;
  /** Extra inputs passed straight through to the resolved field component (e.g. autocomplete-field's `source`). */
  readonly props?: Readonly<Record<string, unknown>>;
  /** Extra sync validators beyond `required` -- `required` is always applied as `Validators.required`, don't repeat it here. */
  readonly validators?: readonly ValidatorFn[];
  readonly asyncValidators?: readonly AsyncValidatorFn[];
  /** Overrides the default error text for a specific validator key (e.g. `{ email: 'Enter a real email address.' }`). See `resolveFieldErrorMessage`. */
  readonly errorMessages?: Readonly<Record<string, string>>;
  /** Excluded from anything persisted to local draft storage or synced to a server (architecture §7.7) -- a password, SSN, or similar. The value still lives on the live `FormControl`; only draft persistence skips it. */
  readonly sensitive?: boolean;
}
