import { preferServerOnConflict } from './draft-conflict-resolution';

describe('preferServerOnConflict', () => {
  it('always defers to the server, never silently keeping or merging the draft', () => {
    expect(preferServerOnConflict({ a: 1 }, { a: 2 })).toBe('useServer');
  });
});
