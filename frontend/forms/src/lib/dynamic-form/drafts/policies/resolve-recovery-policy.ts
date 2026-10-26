import type { DraftRecoveryPolicy } from '../../../contracts/draft';

/** Automatic restoration when compatibility/ownership are clear is the suitable default (architecture §7.7). */
export const DEFAULT_RECOVERY_POLICY: DraftRecoveryPolicy = 'auto';

/** A form's own policy wins; fall back to the framework/application default otherwise. Configuration precedence, same direction as architecture §8 (field-level override beats form-level beats global). */
export function resolveRecoveryPolicy(perForm: DraftRecoveryPolicy | undefined, globalDefault: DraftRecoveryPolicy = DEFAULT_RECOVERY_POLICY): DraftRecoveryPolicy {
  return perForm ?? globalDefault;
}
