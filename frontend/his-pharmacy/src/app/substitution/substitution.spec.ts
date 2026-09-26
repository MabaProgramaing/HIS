import {
  SubstitutionRule,
  decisionTone,
  scopeNeedsTarget,
  specificity,
} from './substitution.models';
import { ShortageBoardRow, unresolvedReason } from '../shortages/shortage.models';

function rule(overrides: Partial<SubstitutionRule> = {}): SubstitutionRule {
  return {
    id: 'rule-1',
    facilityId: null,
    alternativeType: null,
    scope: 'Enterprise',
    scopeEntityId: null,
    scopeName: null,
    decision: 'Allowed',
    effectiveFrom: '2026-01-01',
    effectiveTo: null,
    approvedByUserId: 'user-1',
    approvedByName: 'Pat Pharm',
    approvedAt: '2026-01-01T09:00:00Z',
    notes: null,
    isActive: true,
    ...overrides,
  };
}

function boardRow(overrides: Partial<ShortageBoardRow> = {}): ShortageBoardRow {
  return {
    shortage: {
      id: 'shortage-1',
      medicationConceptId: 'concept-1',
      medicationName: 'Test medicine',
      medicationProductId: null,
      productName: null,
      pharmacyLocationId: null,
      pharmacyLocationName: null,
      severity: 'Critical',
      startDate: '2026-06-01',
      endDate: null,
      expectedResolutionDate: null,
      reasonItemId: null,
      reasonName: null,
      source: null,
      guidance: null,
      declaredByUserId: 'user-1',
      declaredByName: 'Pat Pharm',
      declaredAt: '2026-06-01T08:00:00Z',
      resolvedAt: null,
      isActive: true,
      alternatives: [],
    } as unknown as ShortageBoardRow['shortage'],
    onHandQuantity: 0,
    openOrderCount: 3,
    affectedPatientCount: 2,
    hasUsableAlternative: false,
    eligibleAlternativeCount: 0,
    isUnresolved: true,
    coverDays: 0,
    supplierLeadTimeDays: null,
    coverStatus: 'Short',
    ...overrides,
  };
}

describe('substitution rules (HIS-097)', () => {
  it('orders rules the way the server resolves them', () => {
    const wide = rule();
    const forClass = rule({ id: 'rule-2', scope: 'TherapeuticClass', scopeEntityId: 'class-1' });
    const forMedicine = rule({ id: 'rule-3', scope: 'Concept', scopeEntityId: 'concept-1' });
    const atFacility = rule({ id: 'rule-4', facilityId: 'facility-1' });
    const byKind = rule({ id: 'rule-5', alternativeType: 'TherapeuticInterchange' });

    expect(specificity(forMedicine)).toBeGreaterThan(specificity(forClass));
    expect(specificity(forClass)).toBeGreaterThan(specificity(wide));

    // A facility's own rule, and one that names the kind of swap, are both narrower than the plain
    // hospital-wide position.
    expect(specificity(atFacility)).toBeGreaterThan(specificity(wide));
    expect(specificity(byKind)).toBeGreaterThan(specificity(wide));
  });

  it('knows which scopes need something named', () => {
    expect(scopeNeedsTarget('Enterprise')).toBe(false);
    expect(scopeNeedsTarget('Concept')).toBe(true);
    expect(scopeNeedsTarget('TherapeuticClass')).toBe(true);
    expect(scopeNeedsTarget('SubstitutionGroup')).toBe(true);
  });

  it('marks forbidden as the one to notice', () => {
    expect(decisionTone('Allowed')).toBe('success');
    expect(decisionTone('RequiresAcknowledgement')).toBe('warn');
    expect(decisionTone('Forbidden')).toBe('danger');
  });
});

describe('unresolved shortages (HIS-097)', () => {
  it('names which conversation the shortage needs', () => {
    // Three different problems, three different people to ring.
    expect(unresolvedReason(boardRow())).toBe('none');

    expect(
      unresolvedReason(
        boardRow({
          shortage: { ...boardRow().shortage, alternatives: [{} as never] },
          hasUsableAlternative: false,
        }),
      ),
    ).toBe('allShort');

    // Something is in stock and the hospital's own rules will not let anybody dispense it.
    expect(
      unresolvedReason(
        boardRow({
          shortage: { ...boardRow().shortage, alternatives: [{} as never] },
          hasUsableAlternative: true,
        }),
      ),
    ).toBe('forbidden');

    expect(unresolvedReason(boardRow({ isUnresolved: false }))).toBeNull();
  });
});
