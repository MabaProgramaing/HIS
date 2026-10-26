import type { FieldDefinition } from './field-definition.contract';

/** Phase 2 scope: a flat list of fields. Nested groups/arrays are `collections`, Phase 4. */
export interface FormDefinition {
  readonly id: string;
  readonly fields: readonly FieldDefinition[];
}
