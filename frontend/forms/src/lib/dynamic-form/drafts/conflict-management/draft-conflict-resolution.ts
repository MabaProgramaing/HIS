/**
 * What to do once `hasDraftConflict` is true. No strategy here invents an automatic merge --
 * architecture §7.7/risk-register: "never overwrite newer server or local data silently." A host
 * supplies its own resolver (e.g. "ask the user", or a domain-specific merge); the only thing
 * this module guarantees is that NOT resolving (ignoring the conflict) is never the silent
 * default.
 */
export type DraftConflictResolution = 'useDraft' | 'useServer' | 'merge';

export type DraftConflictResolver<TValue extends Record<string, unknown> = Record<string, unknown>> = (
  draftValue: TValue,
  serverValue: TValue,
) => DraftConflictResolution;

/** The deliberately unopinionated default: always defer to the server's value until a host supplies its own resolver. Safer than guessing which side "should" win. */
export const preferServerOnConflict: DraftConflictResolver = () => 'useServer';
