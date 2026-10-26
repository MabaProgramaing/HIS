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
  /** Grid columns out of 12 this field spans. Defaults to 12 (a full row) when omitted. */
  readonly colSpan?: number;
  /** Extra inputs passed straight through to the resolved field component (e.g. autocomplete-field's `source`). */
  readonly props?: Readonly<Record<string, unknown>>;
}
