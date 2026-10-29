import type { FormDefinition } from '../../contracts/configuration';

/**
 * Fills in the defaults a host didn't specify (`colSpan`) -- kept separate from the contract so the
 * contract stays a pure data shape, not a place to hide behaviour. A textarea always takes a full row
 * (a narrative squeezed into a third of the width wraps every few words); every other field without a
 * `colSpan` is left unset so the grid flows it by the width the form actually has.
 */
export function normalizeFormDefinition(definition: FormDefinition): FormDefinition {
  return {
    ...definition,
    fields: definition.fields.map((field) =>
      field.colSpan === undefined && 'fieldType' in field && field.fieldType === 'textarea' ? { ...field, colSpan: 12 } : field,
    ),
  };
}
