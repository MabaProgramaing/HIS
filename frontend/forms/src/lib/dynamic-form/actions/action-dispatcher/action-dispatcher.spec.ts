import type { FormAction, FormActionContext } from '../../../contracts/action';
import { createActionDispatcher } from './action-dispatcher';

function fakeContext(): FormActionContext {
  return { form: {} as never, value: () => ({}), reset: jest.fn() };
}

describe('createActionDispatcher', () => {
  it('dispatches to the registered action matching the type', () => {
    const dispatcher = createActionDispatcher();
    const execute = jest.fn();
    const action: FormAction = { type: 'custom', execute };

    dispatcher.register(action);
    const context = fakeContext();
    dispatcher.dispatch('custom', context);

    expect(execute).toHaveBeenCalledWith(context);
  });

  it('reports whether a type is registered', () => {
    const dispatcher = createActionDispatcher();
    expect(dispatcher.has('save')).toBe(false);

    dispatcher.register({ type: 'save', execute: jest.fn() });
    expect(dispatcher.has('save')).toBe(true);
  });

  it('throws a clear error for an unregistered action type', () => {
    const dispatcher = createActionDispatcher();
    expect(() => dispatcher.dispatch('missing', fakeContext())).toThrow(/No action registered for type "missing"/);
  });
});
