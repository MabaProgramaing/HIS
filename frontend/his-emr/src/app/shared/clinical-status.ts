/**
 * The EMR's single status vocabulary (Master EMR Spec §71/§72). Every clinical record type has
 * its own status enum, but a clinician reads them all the same way, so the same word must always
 * get the same treatment: "Cancelled" looks identical on an order, a note and an admission.
 *
 * Tone is never the only signal -- each tone also carries a glyph, so status survives greyscale
 * printing and colour-vision deficiency (spec §82).
 */
export type ClinicalTone = 'neutral' | 'info' | 'active' | 'success' | 'warning' | 'danger';

const TONE_BY_STATUS: Record<string, ClinicalTone> = {
  // Not yet real: unfinished or superseded records.
  draft: 'neutral',
  entered: 'neutral',
  enterederror: 'neutral',
  inactive: 'neutral',
  unknown: 'neutral',
  notdone: 'neutral',
  superseded: 'neutral',
  historical: 'neutral',
  resolved: 'neutral',
  discharged: 'neutral',
  completed: 'success',
  closed: 'neutral',

  // In flight: requested, moving through a department, not yet resolved.
  planned: 'info',
  ordered: 'info',
  placed: 'info',
  requested: 'info',
  pending: 'info',
  accepted: 'info',
  scheduled: 'info',
  collected: 'info',
  inprogress: 'info',
  preliminary: 'info',
  partial: 'info',
  submitted: 'info',
  underreview: 'info',
  received: 'info',

  // Current and clinically live.
  active: 'active',
  current: 'active',
  open: 'active',
  admitted: 'active',
  inforce: 'active',
  administered: 'success',

  // Finished and trustworthy.
  final: 'success',
  signed: 'success',
  verified: 'success',
  confirmed: 'success',
  given: 'success',
  normal: 'success',
  dispensed: 'success',
  granted: 'success',
  reconciled: 'success',
  resulted: 'success',
  reported: 'success',
  acknowledged: 'success',

  // Needs a human decision.
  onhold: 'warning',
  held: 'warning',
  suspended: 'warning',
  amended: 'warning',
  corrected: 'warning',
  abnormal: 'warning',
  overdue: 'warning',
  late: 'warning',
  due: 'warning',
  unconfirmed: 'warning',
  unverified: 'warning',
  refuted: 'warning',
  awaiting: 'warning',

  // Failed, stopped, or dangerous.
  critical: 'danger',
  cancelled: 'danger',
  rejected: 'danger',
  declined: 'danger',
  missed: 'danger',
  refused: 'danger',
  discontinued: 'danger',
  stopped: 'danger',
  expired: 'danger',
  revoked: 'danger',
  failed: 'danger',
  notgiven: 'danger',
  deceased: 'danger',
};

const GLYPH_BY_TONE: Record<ClinicalTone, string> = {
  neutral: '○',
  info: '◔',
  active: '●',
  success: '✓',
  warning: '▲',
  danger: '✕',
};

/** Severity ladder shared by allergies, alerts and findings (spec §72). */
export type ClinicalSeverity = 'informational' | 'warning' | 'high' | 'critical';

const SEVERITY_BY_WORD: Record<string, ClinicalSeverity> = {
  info: 'informational',
  informational: 'informational',
  low: 'informational',
  mild: 'informational',
  routine: 'informational',
  minor: 'informational',

  moderate: 'warning',
  medium: 'warning',
  warning: 'warning',
  unabletoassess: 'warning',

  severe: 'high',
  high: 'high',
  major: 'high',
  urgent: 'high',

  lifethreatening: 'critical',
  critical: 'critical',
  fatal: 'critical',
  stat: 'critical',
};

const TONE_BY_SEVERITY: Record<ClinicalSeverity, ClinicalTone> = {
  informational: 'neutral',
  warning: 'warning',
  high: 'danger',
  critical: 'danger',
};

function normalize(value: string): string {
  return value.replace(/[\s_-]/g, '').toLowerCase();
}

export function clinicalTone(status: string | null | undefined): ClinicalTone {
  return status ? (TONE_BY_STATUS[normalize(status)] ?? 'neutral') : 'neutral';
}

export function clinicalGlyph(tone: ClinicalTone): string {
  return GLYPH_BY_TONE[tone];
}

export function clinicalSeverity(value: string | null | undefined): ClinicalSeverity {
  return value ? (SEVERITY_BY_WORD[normalize(value)] ?? 'informational') : 'informational';
}

export function severityTone(value: string | null | undefined): ClinicalTone {
  return TONE_BY_SEVERITY[clinicalSeverity(value)];
}

/** Splits a PascalCase enum value into readable words ("InProgress" -> "In Progress"). */
export function humanizeStatus(value: string | null | undefined): string {
  if (!value) {
    return '—';
  }

  return value.replace(/([a-z0-9])([A-Z])/g, '$1 $2');
}
