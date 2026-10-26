import type { FormActionContext } from '../../../contracts/action';
import { createCancelAction } from './create-cancel-action';

describe('createCancelAction', () => {
  it('restores the original value via context.reset(), same mechanism as reset but its own action type', () => {
    const reset = jest.fn();
    const context: FormActionContext = { form: {} as never, value: () => ({}), reset };
    const action = createCancelAction({ name: 'Original' });

    expect(action.type).toBe('cancel');
    action.execute(context);

    expect(reset).toHaveBeenCalledWith({ name: 'Original' });
  });
});
