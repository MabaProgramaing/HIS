import type { DraftIdentity } from './draft-identity.contract';

/**
 * One saved draft. `baseVersion` is whatever version token the record had WHEN this draft was
 * started (`null` for a fresh Create, nothing to version against) -- conflict-detection compares
 * it to the record's CURRENT version to tell "this draft is still based on the latest data" from
 * "the record changed on the server since" (architecture §7.7).
 */
export interface DraftRecord<TValue extends Record<string, unknown> = Record<string, unknown>> {
  readonly identity: DraftIdentity;
  readonly formVersion: string;
  readonly value: TValue;
  readonly savedAt: string;
  readonly baseVersion: string | null;
}
