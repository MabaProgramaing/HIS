import type { FormActionContext } from '../../../contracts/action';
import { createResetAction } from './create-reset-action';

describe('createResetAction', () => {
  it('calls context.reset() with the given value', () => {
    const reset = jest.fn();
    const context: FormActionContext = { form: {} as never, value: () => ({}), reset };

    createResetAction({ name: 'Alice' }).execute(context);

    expect(reset).toHaveBeenCalledWith({ name: 'Alice' });
  });
});
