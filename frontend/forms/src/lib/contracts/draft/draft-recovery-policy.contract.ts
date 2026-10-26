/**
 * `'auto'`: restore silently when compatibility/ownership are clear -- the suitable default
 * (architecture §7.7). `'prompt'`: a draft exists but something's ambiguous (conflict, schema
 * change) -- ask before applying. `'discard'`: never recover for this form, e.g. a short-lived
 * quick-entry dialog where resuming stale input would be more confusing than helpful.
 */
export type DraftRecoveryPolicy = 'auto' | 'prompt' | 'discard';
