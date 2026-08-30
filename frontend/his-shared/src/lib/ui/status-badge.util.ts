export type StatusBadgeTone = 'success' | 'warning' | 'danger' | 'info' | 'neutral';

/** Maps a raw API status/name string (e.g. "Approved", "PendingApproval") onto a semantic badge
 * color. Best-effort keyword lookup shared across every HR list/detail page that renders a status
 * column as a colored pill instead of plain text -- cosmetic only, falls back to neutral grey for
 * anything unrecognized rather than guessing wrong. */
const BADGE_TONES: Record<string, StatusBadgeTone> = {
  approved: 'success',
  active: 'success',
  verified: 'success',
  completed: 'success',
  published: 'success',
  posted: 'success',
  paid: 'success',
  filled: 'success',
  resolved: 'success',
  closed: 'success',
  applied: 'success',
  locked: 'success',
  compliant: 'success',
  passed: 'success',
  eligible: 'success',
  pending: 'warning',
  draft: 'warning',
  review: 'warning',
  approval: 'warning',
  scheduled: 'warning',
  pendingapproval: 'warning',
  pendingverification: 'warning',
  pendingreview: 'warning',
  selfreview: 'warning',
  expiring: 'warning',
  missing: 'warning',
  onhold: 'warning',
  modified: 'warning',
  onleave: 'warning',
  submitted: 'warning',
  acknowledged: 'warning',
  investigating: 'warning',
  open: 'info',
  new: 'info',
  inprogress: 'info',
  enrolled: 'info',
  assigned: 'info',
  reopened: 'info',
  rejected: 'danger',
  cancelled: 'danger',
  expired: 'danger',
  terminated: 'danger',
  suspended: 'danger',
  revoked: 'danger',
  failed: 'danger',
  noshow: 'danger',
  overdue: 'danger',
  nonCompliant: 'danger',
  noncompliant: 'danger',
  ineligible: 'danger',
  voided: 'danger',
  reversed: 'danger',
};

/** Cosmetic status -> badge tone lookup. Case-insensitive; unrecognized or empty input returns 'neutral'. */
export function statusBadgeTone(status: string | null | undefined): StatusBadgeTone {
  return status ? (BADGE_TONES[status.toLowerCase()] ?? 'neutral') : 'neutral';
}
