import type { FieldRule } from '../../../contracts/rule';
import { evaluateFieldRules } from './evaluate-field-rules';

describe('evaluateFieldRules', () => {
  it('returns the default state for a field with no rules', () => {
    const resolved = evaluateFieldRules([], {});
    expect(resolved.get('anything')).toBeUndefined();
  });

  it('folds multiple effects targeting the same field into one resolved state', () => {
    const rules: FieldRule[] = [
      { targetKey: 'ssn', dependsOn: ['country'], effect: 'visible', evaluate: (v) => v['country'] === 'US' },
      { targetKey: 'ssn', dependsOn: ['country'], effect: 'required', evaluate: (v) => v['country'] === 'US' },
    ];

    expect(evaluateFieldRules(rules, { country: 'US' }).get('ssn')).toEqual({ visible: true, required: true, disabled: false });
    expect(evaluateFieldRules(rules, { country: 'CA' }).get('ssn')).toEqual({ visible: false, required: false, disabled: false });
  });

  it('evaluates independently per field', () => {
    const rules: FieldRule[] = [
      { targetKey: 'a', dependsOn: [], effect: 'disabled', evaluate: () => true },
      { targetKey: 'b', dependsOn: [], effect: 'visible', evaluate: () => false },
    ];

    const resolved = evaluateFieldRules(rules, {});
    expect(resolved.get('a')).toEqual({ visible: true, required: false, disabled: true });
    expect(resolved.get('b')).toEqual({ visible: false, required: false, disabled: false });
  });
});
