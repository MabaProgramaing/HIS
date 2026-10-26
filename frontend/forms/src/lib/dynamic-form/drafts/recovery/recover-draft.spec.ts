import type { FormDefinition } from '../../../contracts/configuration';
import type { DraftRecord } from '../../../contracts/draft';
import { recoverDraft } from './recover-draft';

const DEFINITION: FormDefinition = { id: 'contact', version: 'v1', fields: [{ key: 'name', fieldType: 'text' }] };

function draft(overrides: Partial<DraftRecord> = {}): DraftRecord {
  return {
    identity: { userId: 'u1', formId: 'contact', mode: 'create', recordId: null },
    formVersion: 'v1',
    value: { name: 'Alice' },
    savedAt: new Date().toISOString(),
    baseVersion: null,
    ...overrides,
  };
}

describe('recoverDraft', () => {
  it('reports "none" when there is no draft', () => {
    expect(recoverDraft(null, DEFINITION, 'auto')).toEqual({ kind: 'none' });
  });

  it('restores immediately under the "auto" policy', () => {
    expect(recoverDraft(draft(), DEFINITION, 'auto')).toEqual({ kind: 'restored', value: { name: 'Alice' } });
  });

  it('holds for confirmation under the "prompt" policy', () => {
    const d = draft();
    expect(recoverDraft(d, DEFINITION, 'prompt')).toEqual({ kind: 'needs-confirmation', draft: d });
  });

  it('discards under the "discard" policy without ever restoring it', () => {
    expect(recoverDraft(draft(), DEFINITION, 'discard')).toEqual({ kind: 'discarded', reason: 'policy' });
  });

  it('discards a schema-incompatible draft outright, even under "auto"', () => {
    const outdated = draft({ formVersion: 'v0-old' });
    expect(recoverDraft(outdated, DEFINITION, 'auto')).toEqual({ kind: 'discarded', reason: 'incompatible-schema' });
  });

  it('a definition with no version at all never considers a draft incompatible', () => {
    const noVersionDefinition: FormDefinition = { id: 'contact', fields: [] };
    expect(recoverDraft(draft({ formVersion: 'anything' }), noVersionDefinition, 'auto')).toEqual({
      kind: 'restored',
      value: { name: 'Alice' },
    });
  });
});
