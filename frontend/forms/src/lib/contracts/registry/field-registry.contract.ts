import type { Type } from '@angular/core';
import type { FieldDefinition } from '../configuration';

/**
 * What a field type registers under the field registry: the component the engine instantiates,
 * plus how a `FieldDefinition` maps onto that component's own `@Input()`s. Registries "define
 * discovery/resolution ... they do not execute an action, validate a form, submit an HTTP request,
 * or contain UI rendering logic" (architecture §3.1) -- `toInputs` is pure mapping, nothing else.
 */
export interface FieldRegistryEntry {
  readonly component: Type<unknown>;
  toInputs(definition: FieldDefinition): Readonly<Record<string, unknown>>;
}
