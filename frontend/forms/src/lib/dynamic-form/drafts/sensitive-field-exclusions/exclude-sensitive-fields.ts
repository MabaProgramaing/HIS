import { isArrayFieldDefinition } from '../../../contracts/collection';
import type { FormDefinition } from '../../../contracts/configuration';

/**
 * Strips every field marked `sensitive: true` before a value is persisted to local draft storage
 * or synced to a server (architecture §7.7) -- the live `FormControl` keeps the real value for
 * the current session; only draft PERSISTENCE skips it. Array-field rows are walked recursively
 * through their own `itemDefinition`, since a sensitive field can live inside a repeatable row
 * too.
 */
export function excludeSensitiveFields(value: Readonly<Record<string, unknown>>, definition: FormDefinition): Record<string, unknown> {
  const result: Record<string, unknown> = { ...value };

  for (const field of definition.fields) {
    if (isArrayFieldDefinition(field)) {
      const rows = (result[field.key] as Readonly<Record<string, unknown>>[] | undefined) ?? [];
      result[field.key] = rows.map((row) => excludeSensitiveFields(row, field.itemDefinition));
      continue;
    }

    if (field.sensitive) {
      delete result[field.key];
    }
  }

  return result;
}
