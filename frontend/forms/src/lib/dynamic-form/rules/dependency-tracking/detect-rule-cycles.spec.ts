import type { FieldRule } from '../../../contracts/rule';
import { detectRuleCycles } from './detect-rule-cycles';

function rule(targetKey: string, dependsOn: readonly string[]): FieldRule {
  return { targetKey, dependsOn, effect: 'visible', evaluate: () => true };
}

describe('detectRuleCycles', () => {
  it('does not throw for an acyclic dependency chain', () => {
    expect(() => detectRuleCycles([rule('b', ['a']), rule('c', ['b'])])).not.toThrow();
  });

  it('does not throw for an empty rule set', () => {
    expect(() => detectRuleCycles([])).not.toThrow();
  });

  it('throws for a field that depends on itself', () => {
    expect(() => detectRuleCycles([rule('a', ['a'])])).toThrow(/Cyclic field rule dependency/);
  });

  it('throws for a transitive cycle (a -> b -> a)', () => {
    expect(() => detectRuleCycles([rule('a', ['b']), rule('b', ['a'])])).toThrow(/Cyclic field rule dependency/);
  });
});
