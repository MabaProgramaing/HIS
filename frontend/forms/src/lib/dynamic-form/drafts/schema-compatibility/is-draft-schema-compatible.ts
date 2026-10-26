import type { FormDefinition } from '../../../contracts/configuration';
import type { DraftRecord } from '../../../contracts/draft';

/**
 * A draft saved against an OLDER shape of the same form must not be silently injected into the
 * live form (architecture §7.7: "invalid legacy drafts must not be silently injected"). Compares
 * `FormDefinition.version`, not just `id` -- the id identifies WHICH form, the version identifies
 * whether its FIELD SHAPE has changed since. A definition with no `version` at all is treated as
 * never having changed shape, so every one of its drafts stays compatible.
 */
export function isDraftSchemaCompatible(draft: DraftRecord, definition: FormDefinition): boolean {
  if (!definition.version) {
    return true;
  }

  return draft.formVersion === definition.version;
}
