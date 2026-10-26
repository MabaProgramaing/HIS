import type { FormDefinition, FormFieldEntry } from '../configuration';

/**
 * A repeatable row collection inside a `FormDefinition` -- `FormGroup`/`FormArray` structuring
 * values, `RepeatableSection` would render them, `ArrayActions` (add/remove/move) manage them
 * (architecture §7.5). `kind: 'array'` is the ONLY new property on the union with plain
 * `FieldDefinition` -- an existing `FieldDefinition` has no `kind` at all, so `field.kind ===
 * 'array'` safely discriminates without any change to `FieldDefinition` itself or anything built
 * on it in Phases 1-3.
 */
export interface ArrayFieldDefinition {
  readonly kind: 'array';
  readonly key: string;
  readonly label?: string;
  readonly colSpan?: number;
  /** The field list each row is built from -- its own small `FormDefinition`. */
  readonly itemDefinition: FormDefinition;
  readonly minItems?: number;
  readonly maxItems?: number;
}

export function isArrayFieldDefinition(entry: FormFieldEntry): entry is ArrayFieldDefinition {
  return (entry as ArrayFieldDefinition).kind === 'array';
}
