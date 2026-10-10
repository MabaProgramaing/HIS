import { StatTileTone, WorkQueueRow } from '@greenland/his-shared';
import { NavBadgeKey, NavCounts } from '../shared/nav-badge.service';

/** One queue on the dashboard's work list: where its number comes from, and who may open it. */
export interface WorkQueueDefinition {
  readonly key: NavBadgeKey;
  readonly labelKey: string;
  readonly route: string;
  readonly icon: string;
  readonly tone: StatTileTone;
  /** The code the route itself guards -- a row leading to a 403 is worse than no row. */
  readonly permission: string;
}

/**
 * The queues the dashboard shows as work waiting, in the order the work blocks other people.
 *
 * <p>
 * Approvals first, because somebody else is stopped until they happen; then what is arriving at the
 * dock; then what has to leave; then counting, which is nobody's blocker. Each number comes from
 * `NavCounts`, whose own contract is that a count matches what the list shows with its default
 * queue filter -- <i>"a badge of 3 opens onto three rows"</i> -- which is why these rows carry no
 * query parameters of their own.
 * </p>
 *
 * <p>
 * <b>Four of the ten counts are deliberately absent.</b> `expiringLots`, `lowStockScopes` and
 * `recallsActive` already have tiles above, and on <i>different windows</i> -- `expiringLots` looks
 * 90 days ahead while the tile uses the overview's 30. Showing both would put two different numbers
 * for "expiring" on one screen, which is worse than showing one. `receiptsAwaitingInspection` is
 * absent for the same reason: the `pendingReceipts` tile is already it.
 * </p>
 */
export const WORK_QUEUES: readonly WorkQueueDefinition[] = [
  {
    key: 'requisitionsPendingApproval',
    labelKey: 'dashboard.work.requisitionsPendingApproval',
    route: '/requisitions',
    icon: 'pi-file-edit',
    tone: 'warning',
    permission: 'inventory:requisitions:read',
  },
  {
    key: 'departmentRequisitionsPending',
    labelKey: 'dashboard.work.departmentRequisitionsPending',
    route: '/department-requisitions',
    icon: 'pi-file-import',
    tone: 'warning',
    permission: 'inventory:department-requisitions:read',
  },
  {
    key: 'asnsAnnounced',
    labelKey: 'dashboard.work.asnsAnnounced',
    route: '/asns',
    icon: 'pi-truck',
    tone: 'primary',
    permission: 'inventory:asn:read',
  },
  {
    key: 'transfersInTransit',
    labelKey: 'dashboard.work.transfersInTransit',
    route: '/stock-transfers',
    icon: 'pi-arrow-right-arrow-left',
    tone: 'primary',
    permission: 'inventory:transfers:read',
  },
  {
    key: 'pickListsOpen',
    labelKey: 'dashboard.work.pickListsOpen',
    route: '/pick-lists',
    icon: 'pi-shopping-bag',
    tone: 'primary',
    permission: 'inventory:picking:read',
  },
  {
    key: 'cycleCountsOpen',
    labelKey: 'dashboard.work.cycleCountsOpen',
    route: '/cycle-counts',
    icon: 'pi-list-check',
    tone: 'neutral',
    permission: 'inventory:cycle-counts:read',
  },
];

/**
 * The rows worth showing: a queue with something in it, that this caller may open.
 *
 * <p>
 * An empty queue is not waiting work, so it is dropped rather than rendered as a zero -- the whole
 * point of the list is that every line on it is something to do. A caller holding none of the read
 * permissions gets an empty array and the section disappears, which is the honest answer for
 * somebody whose job none of this is.
 * </p>
 */
export function toWorkQueueRows(
  counts: NavCounts | null,
  translate: (key: string) => string,
  hasPermission: (code: string) => boolean,
  definitions: readonly WorkQueueDefinition[] = WORK_QUEUES,
): WorkQueueRow[] {
  if (!counts) {
    return [];
  }

  return definitions
    .filter((definition) => hasPermission(definition.permission))
    .map((definition) => ({ definition, count: counts[definition.key] ?? 0 }))
    .filter(({ count }) => count > 0)
    .map(({ definition, count }) => ({
      label: translate(definition.labelKey),
      count,
      route: definition.route,
      icon: definition.icon,
      tone: definition.tone,
    }));
}
