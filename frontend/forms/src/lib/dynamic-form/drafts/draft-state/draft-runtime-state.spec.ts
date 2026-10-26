import { createDraftRuntimeState } from './draft-runtime-state';

describe('createDraftRuntimeState', () => {
  it('starts idle and reflects setSaveStatus', () => {
    const state = createDraftRuntimeState();
    expect(state.saveStatus()).toBe('idle');

    state.setSaveStatus('syncing');
    expect(state.saveStatus()).toBe('syncing');
  });
});
