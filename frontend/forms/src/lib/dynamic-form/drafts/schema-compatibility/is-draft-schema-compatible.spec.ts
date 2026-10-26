import type { DraftRecord } from '../../../contracts/draft';
import { isDraftSchemaCompatible } from './is-draft-schema-compatible';

function draft(formVersion: string): DraftRecord {
  return {
    identity: { userId: 'u1', formId: 'f', mode: 'create', recordId: null },
    formVersion,
    value: {},
    savedAt: new Date().toISOString(),
    baseVersion: null,
  };
}

describe('isDraftSchemaCompatible', () => {
  it('is compatible when the versions match', () => {
    expect(isDraftSchemaCompatible(draft('v2'), { id: 'f', version: 'v2', fields: [] })).toBe(true);
  });

  it('is NOT compatible when the versions differ', () => {
    expect(isDraftSchemaCompatible(draft('v1'), { id: 'f', version: 'v2', fields: [] })).toBe(false);
  });

  it('is always compatible when the definition has no version at all', () => {
    expect(isDraftSchemaCompatible(draft('whatever'), { id: 'f', fields: [] })).toBe(true);
  });
});
