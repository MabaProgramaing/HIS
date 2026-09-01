import { RecordActions, actionsForStatus } from './record-actions';

type OrderStatus = 'Draft' | 'Submitted' | 'Approved' | 'Closed';

describe('actionsForStatus', () => {
  const noop = () => undefined;

  const map: Partial<Record<OrderStatus, RecordActions>> = {
    Draft: {
      primary: { labelKey: 'submit', run: noop },
      secondary: { labelKey: 'edit', run: noop },
      overflow: [{ label: 'Cancel' }],
    },
    Submitted: {
      primary: { labelKey: 'approve', run: noop },
      overflow: [{ label: 'Cancel' }],
    },
    Closed: { primary: null, overflow: [] },
  };

  it('offers exactly one primary per status', () => {
    // The failure this prevents: rendering every reachable transition at once, which is what made a
    // purchase order show Submit, Approve and three Cancels side by side with nothing to say which
    // one was expected.
    expect(actionsForStatus<OrderStatus>('Draft', map).primary?.labelKey).toBe('submit');
    expect(actionsForStatus<OrderStatus>('Submitted', map).primary?.labelKey).toBe('approve');
  });

  it('offers no primary once the record is finished', () => {
    // A closed order is waiting for nothing. A filled button that does nothing useful is worse than
    // no button.
    expect(actionsForStatus<OrderStatus>('Closed', map).primary).toBeNull();
  });

  it('falls back to no actions for a status nobody mapped', () => {
    // A status added to the backend without a UI decision should render nothing, not crash a record
    // screen a pharmacist is standing in front of.
    const actions = actionsForStatus<OrderStatus>('Approved', map);

    expect(actions.primary).toBeNull();
    expect(actions.overflow).toEqual([]);
  });

  it('keeps the secondary optional', () => {
    expect(actionsForStatus<OrderStatus>('Draft', map).secondary?.labelKey).toBe('edit');
    expect(actionsForStatus<OrderStatus>('Submitted', map).secondary).toBeUndefined();
  });
});
