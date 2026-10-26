import type { ResolvedFieldRuleState } from '../rule-evaluation';
import { buildActivePayload } from './build-active-payload';

describe('buildActivePayload', () => {
  it('excludes a key whose rule state says it is hidden', () => {
    const states = new Map<string, ResolvedFieldRuleState>([['state', { visible: false, required: false, disabled: false }]]);

    const payload = buildActivePayload({ country: 'CA', state: 'TX' }, states);

    expect(payload).toEqual({ country: 'CA' });
  });

  it('keeps a key that is disabled for a reason OTHER than being hidden', () => {
    const states = new Map<string, ResolvedFieldRuleState>([['readOnlyField', { visible: true, required: false, disabled: true }]]);

    const payload = buildActivePayload({ readOnlyField: 'kept' }, states);

    expect(payload).toEqual({ readOnlyField: 'kept' });
  });

  it('keeps every key when there are no rule states at all', () => {
    expect(buildActivePayload({ a: 1, b: 2 }, new Map())).toEqual({ a: 1, b: 2 });
  });
});
