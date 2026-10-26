import type { FormAction, FormActionContext } from '../../../contracts/action';

/** Routes a named action (Save/Cancel/Reset/custom) to its registered handler -- definition/dispatch stay separate from the handler's own execution (architecture §7.6). */
export interface ActionDispatcher<TValue extends Record<string, unknown> = Record<string, unknown>> {
  register(action: FormAction<TValue>): void;
  dispatch(type: string, context: FormActionContext<TValue>): void | Promise<void>;
  has(type: string): boolean;
}

export function createActionDispatcher<TValue extends Record<string, unknown> = Record<string, unknown>>(): ActionDispatcher<TValue> {
  const actions = new Map<string, FormAction<TValue>>();

  return {
    register: (action) => actions.set(action.type, action),
    has: (type) => actions.has(type),
    dispatch: (type, context) => {
      const action = actions.get(type);

      if (!action) {
        throw new Error(`No action registered for type "${type}". Register it via ActionDispatcher.register() first.`);
      }

      return action.execute(context);
    },
  };
}
