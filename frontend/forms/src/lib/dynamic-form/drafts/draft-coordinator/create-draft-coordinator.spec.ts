import { FormControl, FormGroup } from '@angular/forms';
import { firstValueFrom, of, throwError } from 'rxjs';
import type { FormDefinition } from '../../../contracts/configuration';
import type { DraftIdentity, DraftSyncTransport } from '../../../contracts/draft';
import { createInMemoryDraftStorage } from '../local-persistence';
import { createDraftCoordinator } from './create-draft-coordinator';

const DEFINITION: FormDefinition = { id: 'contact', version: 'v1', fields: [{ key: 'name', fieldType: 'text' }, { key: 'notes', fieldType: 'text' }] };
const IDENTITY: DraftIdentity = { userId: 'u1', formId: 'contact', mode: 'create', recordId: null };

function buildForm(): FormGroup {
  return new FormGroup({ name: new FormControl(''), notes: new FormControl('') });
}

// `createInMemoryDraftStorage` resolves every Observable synchronously (plain `of()`), so a
// coordinator's load-on-construct and save-on-autosave both complete within the SAME synchronous
// call -- no need to await anything beyond the fake-timer advance that fires the debounce.
describe('createDraftCoordinator', () => {
  beforeEach(() => jest.useFakeTimers());
  afterEach(() => jest.useRealTimers());

  it('GATE: recovery works after an accidental close/reload -- a draft autosaved by one form instance is restored by a fresh one', () => {
    const storage = createInMemoryDraftStorage();

    // First "session": the user types, then the tab/page is lost before they could save.
    const firstForm = buildForm();
    const firstCoordinator = createDraftCoordinator({ form: firstForm, definition: DEFINITION, identity: IDENTITY, storage });
    firstForm.get('name')?.setValue('Alice');
    jest.advanceTimersByTime(1000); // autosave debounce elapses
    firstCoordinator.dispose(); // simulating the accidental close -- NOT a discard

    // "Reload": a brand new form + coordinator, same identity.
    const secondForm = buildForm();
    const secondCoordinator = createDraftCoordinator({ form: secondForm, definition: DEFINITION, identity: IDENTITY, storage });

    expect(secondCoordinator.recovery()).toEqual({ kind: 'restored', value: { name: 'Alice', notes: '' } });
    expect(secondForm.get('name')?.value).toBe('Alice');

    secondCoordinator.dispose();
  });

  it('holds a draft for confirmation under the "prompt" policy, and only applies it once the host accepts', () => {
    const storage = createInMemoryDraftStorage();
    const seedForm = buildForm();
    const seedCoordinator = createDraftCoordinator({ form: seedForm, definition: DEFINITION, identity: IDENTITY, storage });
    seedForm.get('name')?.setValue('Alice');
    jest.advanceTimersByTime(1000);
    seedCoordinator.dispose();

    const form = buildForm();
    const coordinator = createDraftCoordinator({ form, definition: DEFINITION, identity: IDENTITY, storage, recoveryPolicy: 'prompt' });

    expect(coordinator.recovery()?.kind).toBe('needs-confirmation');
    expect(form.get('name')?.value).toBe(''); // not applied yet

    coordinator.applyRecoveredValue();
    expect(form.get('name')?.value).toBe('Alice');

    coordinator.dispose();
  });

  it('discard() removes the draft so a later recovery finds nothing', () => {
    const storage = createInMemoryDraftStorage();
    const form = buildForm();
    const coordinator = createDraftCoordinator({ form, definition: DEFINITION, identity: IDENTITY, storage });
    form.get('name')?.setValue('Alice');
    jest.advanceTimersByTime(1000);

    coordinator.discard();
    coordinator.dispose();

    const laterForm = buildForm();
    const laterCoordinator = createDraftCoordinator({ form: laterForm, definition: DEFINITION, identity: IDENTITY, storage });

    expect(laterCoordinator.recovery()).toEqual({ kind: 'none' });
    laterCoordinator.dispose();
  });

  it('excludes a field marked sensitive from what is actually persisted', async () => {
    const sensitiveDefinition: FormDefinition = {
      id: 'login',
      fields: [{ key: 'username', fieldType: 'text' }, { key: 'password', fieldType: 'text', sensitive: true }],
    };
    const storage = createInMemoryDraftStorage();
    const form = new FormGroup({ username: new FormControl(''), password: new FormControl('') });
    const coordinator = createDraftCoordinator({ form, definition: sensitiveDefinition, identity: { ...IDENTITY, formId: 'login' }, storage });

    form.get('username')?.setValue('alice');
    form.get('password')?.setValue('super-secret');
    jest.advanceTimersByTime(1000);

    const stored = await firstValueFrom(storage.listByUser('u1'));
    expect(stored[0].value).toEqual({ username: 'alice' }); // password never reached storage
    coordinator.dispose();
  });

  it('reports save status through local-save and sync, including sync failure', () => {
    const storage = createInMemoryDraftStorage();
    const form = buildForm();
    let shouldFail = false;
    const syncTransport: DraftSyncTransport = { push: () => (shouldFail ? throwError(() => new Error('offline')) : of(undefined)), pull: () => of(null) };
    const coordinator = createDraftCoordinator({ form, definition: DEFINITION, identity: IDENTITY, storage, syncTransport });

    form.get('name')?.setValue('Alice');
    jest.advanceTimersByTime(1000);
    expect(coordinator.saveStatus()).toBe('synced');

    shouldFail = true;
    form.get('name')?.setValue('Bob');
    jest.advanceTimersByTime(1000);
    expect(coordinator.saveStatus()).toBe('sync-failed');

    coordinator.dispose();
  });
});
