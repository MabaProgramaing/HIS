import type { FormDefinition } from '../../contracts/configuration';

/** Fills in the defaults a host didn't specify (`colSpan`) -- kept separate from the contract so the contract stays a pure data shape, not a place to hide behaviour. */
export function normalizeFormDefinition(definition: FormDefinition): FormDefinition {
  return {
    ...definition,
    fields: definition.fields.map((field) => ({ colSpan: 12, ...field })),
  };
}
