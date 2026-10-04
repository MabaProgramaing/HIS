import { RecallExposureGroup, RecallReconciliation, closureBlockers, exposureTone, needsShortfallExplanation } from './recall.models';

function reconciliation(overrides: Partial<RecallReconciliation> = {}): RecallReconciliation {
  return {
    productRecallId: 'recall-1',
    totalFollowUps: 2,
    openFollowUps: 0,
    quantityDistributed: 8,
    quantityReturned: 8,
    quantityDestroyed: 0,
    quantityNotRetrievable: 0,
    quantityBlocked: 100,
    quantityQuarantined: 100,
    quarantineShortfall: 0,
    quantityUnaccounted: 0,
    canClose: true,
    isReconciled: true,
    ...overrides,
  };
}

function group(overrides: Partial<RecallExposureGroup> = {}): RecallExposureGroup {
  return {
    exposureKind: 'FloorStock',
    wardId: 'ward-1',
    wardName: 'Ward C',
    followUps: 1,
    patients: 0,
    distributed: 6,
    retrieved: 4,
    unaccounted: 2,
    ...overrides,
  };
}

describe('recall closure (HIS-096)', () => {
  it('names what still has to happen before the recall can close', () => {
    expect(closureBlockers(reconciliation())).toEqual([]);

    // Somebody is mid-chase.
    expect(closureBlockers(reconciliation({ openFollowUps: 1 }))).toEqual(['openFollowUps']);

    // Every row closed and two units still on a ward: closing would say something false.
    expect(closureBlockers(reconciliation({ quantityUnaccounted: 2 }))).toEqual(['unaccounted']);

    expect(closureBlockers(reconciliation({ openFollowUps: 1, quantityUnaccounted: 2 }))).toEqual([
      'openFollowUps',
      'unaccounted',
    ]);
  });

  it('asks for a closure note only when the shelf figures do not agree', () => {
    expect(needsShortfallExplanation(reconciliation())).toBe(false);

    // Blocked 100, found 60: usually the batch was issued before the notice arrived — say so.
    expect(needsShortfallExplanation(reconciliation({ quarantineShortfall: 40 }))).toBe(true);
  });

  it('colours the exposure a regulator asks about first', () => {
    expect(exposureTone(group())).toBe('danger');
    expect(exposureTone(group({ unaccounted: 0 }))).toBe('success');
    expect(exposureTone(group({ unaccounted: 0, distributed: 0 }))).toBe('secondary');
  });
});
