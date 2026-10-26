import type { ValidatorFn } from '@angular/forms';
import type { ArrayFieldDefinition } from '../collection/array-field-definition.contract';
import type { FieldDefinition } from './field-definition.contract';

/** A leaf field or a repeatable row collection -- see `ArrayFieldDefinition` (Phase 4, `collections`). */
export type FormFieldEntry = FieldDefinition | ArrayFieldDefinition;

export interface FormDefinition {
  readonly id: string;
  readonly fields: readonly FormFieldEntry[];
  /** Cross-field validators evaluated against the whole `FormGroup` (e.g. "end date after start date"). */
  readonly groupValidators?: readonly ValidatorFn[];
  /** Bumped whenever a field is added/removed/renamed in a way that would make an OLD saved draft unsafe to apply as-is -- `isDraftSchemaCompatible` compares this, not `id` alone (architecture §7.7: "schema changes trigger compatible migration or a recovery choice"). Omit while the definition never changes shape; drafts then never go stale this way. */
  readonly version?: string;
}
