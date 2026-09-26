import { MenuItem } from 'primeng/api';

/**
 * How a record screen decides what to offer.
 *
 * Detail pages currently answer "what can I do here" by rendering every reachable transition at
 * once: `purchase-order-detail` shows up to five buttons in one row, three of which are separate
 * Cancels on different status branches, plus two more stranded in a second action bar three hundred
 * lines further down. Nothing says which one is the expected next step, and the destructive option
 * sits beside the constructive one.
 *
 * A record has exactly one expected next step at any moment. This type makes that the shape of the
 * data rather than a convention people have to remember.
 */
export interface RecordActions {
  /**
   * The one thing this record is waiting for. Null when it is waiting for nothing -- a closed order
   * has no next step, and pretending otherwise is how a filled button ends up doing nothing useful.
   */
  readonly primary: RecordAction | null;

  /** The common non-destructive sibling, at most one. Rendered outlined. */
  readonly secondary?: RecordAction;

  /**
   * Everything else, behind an overflow menu. Destructive entries belong last and must route
   * through ConfirmDialogService rather than firing directly.
   */
  readonly overflow: readonly MenuItem[];
}

export interface RecordAction {
  readonly labelKey: string;
  readonly icon?: string;
  readonly run: () => void;

  /** Set while the action is in flight, so the button can hold its own loading state. */
  readonly busy?: boolean;
}

/**
 * Builds the action set for a record from a status-keyed map.
 *
 * The map is the whole lifecycle in one readable place, which is the point: today the same
 * information is spread across inline `@if (order.status === ...)` branches in two templates, so
 * nobody can see the lifecycle without reading a thousand lines.
 */
export function actionsForStatus<TStatus extends string>(
  status: TStatus,
  map: Partial<Record<TStatus, RecordActions>>,
): RecordActions {
  return map[status] ?? { primary: null, overflow: [] };
}
