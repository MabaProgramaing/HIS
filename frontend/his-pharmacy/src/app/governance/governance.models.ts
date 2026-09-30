/** What the review concluded about one break-glass access (spec §47; HIS-099). */
export type BreakGlassReviewOutcome = 'Appropriate' | 'Inappropriate' | 'NeedsFollowUp';

export interface BreakGlassAccess {
  id: string;
  appUserId: string;
  userName: string;
  patientId: string;
  patientName: string;
  mrn: string | null;
  reason: string;
  reasonName: string | null;
  openedAt: string;
  expiresAt: string;
  isOpen: boolean;
  needsReview: boolean;
  reviewOutcome: BreakGlassReviewOutcome | null;
  reviewedAt: string | null;
  reviewedByName: string | null;
  reviewNote: string | null;
}

export interface PharmacyInboxSource {
  source: string;
  handled: number;
  lastHandledAt: string | null;
  lastMessageType: string | null;
}

export interface PharmacyOutboxSummary {
  eventId: string;
  eventType: string;
  aggregateType: string;
  aggregateId: string;
  status: string;
  attemptCount: number;
  occurredAt: string;
  lastAttemptAt: string | null;
  error: string | null;
}

export interface PharmacyDiagnostics {
  outboxPending: number;
  outboxFailed: number;
  outboxPublished: number;
  recentFailures: PharmacyOutboxSummary[];
  recent: PharmacyOutboxSummary[];
  inbound: PharmacyInboxSource[];
}

export const BREAK_GLASS_OUTCOMES: BreakGlassReviewOutcome[] = [
  'Appropriate',
  'Inappropriate',
  'NeedsFollowUp',
];

/**
 * The reason has to say something a reviewer can read afterwards. Mirrors
 * `BreakGlassRules.MinimumReasonLength` so the dialog asks before the server refuses — the point is
 * not the length, it is that somebody reading the list can tell what happened.
 */
export const MINIMUM_REASON_LENGTH = 10;

export function isReasonEnough(reason: string): boolean {
  return reason.trim().length >= MINIMUM_REASON_LENGTH;
}

/** Anything but "appropriate" is something somebody has to act on, so it needs words. */
export function reviewNeedsNote(outcome: BreakGlassReviewOutcome): boolean {
  return outcome !== 'Appropriate';
}

export function outcomeTone(outcome: BreakGlassReviewOutcome | null): 'success' | 'danger' | 'warn' | 'secondary' {
  switch (outcome) {
    case 'Appropriate':
      return 'success';
    case 'Inappropriate':
      return 'danger';
    case 'NeedsFollowUp':
      return 'warn';
    default:
      return 'secondary';
  }
}

/**
 * Whether the integration is healthy enough to say so plainly. A backlog is not a failure; a failure
 * is. Both are shown, and only one of them is red.
 */
export function diagnosticsTone(diagnostics: PharmacyDiagnostics): 'danger' | 'warn' | 'success' {
  if (diagnostics.outboxFailed > 0) {
    return 'danger';
  }

  return diagnostics.outboxPending > 0 ? 'warn' : 'success';
}

/** A source that has never delivered anything is worth noticing on a quiet page. */
export function sourceIsSilent(source: PharmacyInboxSource): boolean {
  return source.handled === 0;
}
