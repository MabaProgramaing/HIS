import {
  PharmacyDiagnostics,
  PharmacyInboxSource,
  diagnosticsTone,
  isReasonEnough,
  outcomeTone,
  reviewNeedsNote,
  sourceIsSilent,
} from './governance.models';

function diagnostics(overrides: Partial<PharmacyDiagnostics> = {}): PharmacyDiagnostics {
  return {
    outboxPending: 0,
    outboxFailed: 0,
    outboxPublished: 120,
    recentFailures: [],
    recent: [],
    inbound: [],
    ...overrides,
  };
}

function source(overrides: Partial<PharmacyInboxSource> = {}): PharmacyInboxSource {
  return {
    source: 'emr',
    handled: 12,
    lastHandledAt: '2026-06-01T09:00:00Z',
    lastMessageType: 'MedicationOrderEvent',
    ...overrides,
  };
}

describe('break-glass (HIS-099)', () => {
  it('will not accept a reason nobody could read afterwards', () => {
    expect(isReasonEnough('x')).toBe(false);
    expect(isReasonEnough('   ')).toBe(false);
    expect(isReasonEnough('asked me')).toBe(false);

    expect(isReasonEnough('Ward rang about an interaction with a home medicine.')).toBe(true);
  });

  it('asks for a note on any verdict somebody has to act on', () => {
    expect(reviewNeedsNote('Appropriate')).toBe(false);
    expect(reviewNeedsNote('Inappropriate')).toBe(true);
    expect(reviewNeedsNote('NeedsFollowUp')).toBe(true);
  });

  it('colours the verdict', () => {
    expect(outcomeTone('Appropriate')).toBe('success');
    expect(outcomeTone('Inappropriate')).toBe('danger');
    expect(outcomeTone('NeedsFollowUp')).toBe('warn');
    expect(outcomeTone(null)).toBe('secondary');
  });
});

describe('integration health (HIS-099)', () => {
  it('separates a backlog from a failure', () => {
    // A queue is not a fault; a failure is. Only one of them is red.
    expect(diagnosticsTone(diagnostics())).toBe('success');
    expect(diagnosticsTone(diagnostics({ outboxPending: 8 }))).toBe('warn');
    expect(diagnosticsTone(diagnostics({ outboxFailed: 1 }))).toBe('danger');

    // A failure outranks a backlog.
    expect(diagnosticsTone(diagnostics({ outboxPending: 8, outboxFailed: 1 }))).toBe('danger');
  });

  it('notices a source that has never said anything', () => {
    expect(sourceIsSilent(source())).toBe(false);
    expect(sourceIsSilent(source({ handled: 0, lastHandledAt: null }))).toBe(true);
  });
});
