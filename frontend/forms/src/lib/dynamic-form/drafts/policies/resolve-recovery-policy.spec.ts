import { DEFAULT_RECOVERY_POLICY, resolveRecoveryPolicy } from './resolve-recovery-policy';

describe('resolveRecoveryPolicy', () => {
  it('defaults to "auto"', () => {
    expect(DEFAULT_RECOVERY_POLICY).toBe('auto');
  });

  it("uses the form's own policy when given", () => {
    expect(resolveRecoveryPolicy('prompt')).toBe('prompt');
  });

  it('falls back to the global default when the form has none', () => {
    expect(resolveRecoveryPolicy(undefined)).toBe('auto');
    expect(resolveRecoveryPolicy(undefined, 'discard')).toBe('discard');
  });
});
