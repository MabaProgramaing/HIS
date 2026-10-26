import type { ValidatorFn } from '@angular/forms';
import type { FieldDefinition } from './field-definition.contract';

/** Phase 2 scope: a flat list of fields. Nested groups/arrays are `collections`, Phase 4. */
export interface FormDefinition {
  readonly id: string;
  readonly fields: readonly FieldDefinition[];
  /** Cross-field validators evaluated against the whole `FormGroup` (e.g. "end date after start date"). */
  readonly groupValidators?: readonly ValidatorFn[];
}
