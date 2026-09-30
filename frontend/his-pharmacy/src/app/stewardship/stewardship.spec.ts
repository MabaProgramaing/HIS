import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import {
  AntimicrobialPolicy,
  StewardshipWorklistRow,
  flagTone,
  primaryFlag,
} from './stewardship.models';
import { StewardshipPage } from './stewardship.page';
import { StewardshipService } from './stewardship.service';

function row(overrides: Partial<StewardshipWorklistRow> = {}): StewardshipWorklistRow {
  return {
    pharmacyOrderId: 'order-1',
    courseId: 'course-1',
    patientId: 'patient-1',
    patientName: 'Test Patient',
    mrn: 'MRN-1',
    wardId: 'ward-1',
    wardName: 'Medical',
    medicationDisplay: 'Levofloxacin 750 mg',
    medicationConceptId: 'concept-1',
    antimicrobialLevel: 'Restricted',
    route: 'IV',
    startDate: '2026-06-04',
    daysOfTherapy: 7,
    reviewDueDate: '2026-06-07',
    reviewDue: true,
    plannedDurationDays: 7,
    durationExceeded: false,
    hasIndication: true,
    indicationItemId: 'indication-1',
    indicationName: 'Hospital-acquired pneumonia',
    hasCultureResult: true,
    deEscalationOpportunity: true,
    intravenousToOralCandidate: true,
    oralEquivalentConceptId: 'concept-2',
    oralEquivalentName: 'Levofloxacin oral',
    isAuthorized: true,
    requiresAuthorization: true,
    ...overrides,
  };
}

function policy(overrides: Partial<AntimicrobialPolicy> = {}): AntimicrobialPolicy {
  return {
    id: null,
    facilityId: null,
    authorizationThreshold: 'ApprovalRequired',
    reviewIntervalDays: 3,
    maxDurationDays: 14,
    requireIndication: false,
    scopeSource: 'BuiltIn',
    ...overrides,
  };
}

interface PageInternals {
  rows(): StewardshipWorklistRow[];
  stopReason: string;
  stop(row: StewardshipWorklistRow): void;
  savePolicy(current: AntimicrobialPolicy, change: Record<string, unknown>): void;
}

describe('stewardship flags (HIS-089)', () => {
  it('says the one thing worth asking, most serious first', () => {
    // An agent nobody approved outranks everything else on the row.
    expect(primaryFlag(row({ isAuthorized: false, durationExceeded: true }))).toBe('unauthorized');

    expect(primaryFlag(row({ isAuthorized: true, durationExceeded: true }))).toBe('durationExceeded');

    expect(primaryFlag(row({ durationExceeded: false }))).toBe('deEscalate');

    expect(primaryFlag(row({ durationExceeded: false, deEscalationOpportunity: false }))).toBe('ivToOral');

    expect(
      primaryFlag(row({ durationExceeded: false, deEscalationOpportunity: false, intravenousToOralCandidate: false })),
    ).toBe('reviewDue');

    expect(
      primaryFlag(
        row({
          durationExceeded: false,
          deEscalationOpportunity: false,
          intravenousToOralCandidate: false,
          reviewDue: false,
          hasIndication: false,
        }),
      ),
    ).toBe('noIndication');

    // A course doing exactly what it should says nothing, which is how the list stays readable.
    expect(
      primaryFlag(
        row({
          durationExceeded: false,
          deEscalationOpportunity: false,
          intravenousToOralCandidate: false,
          reviewDue: false,
        }),
      ),
    ).toBeNull();
  });

  it('tones the flag by how much it matters', () => {
    expect(flagTone('unauthorized')).toBe('danger');
    expect(flagTone('durationExceeded')).toBe('danger');
    expect(flagTone('ivToOral')).toBe('warn');
    expect(flagTone(null)).toBe('secondary');
  });
});

describe('StewardshipPage (HIS-089)', () => {
  let stopCourse: jest.Mock;
  let savePolicy: jest.Mock;

  function configure(rows: StewardshipWorklistRow[]) {
    stopCourse = jest.fn().mockReturnValue(of({ id: 'course-1' }));
    savePolicy = jest.fn().mockReturnValue(of({ id: 'policy-1' }));

    TestBed.configureTestingModule({
      imports: [StewardshipPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: StewardshipService,
          useValue: {
            worklist: () => of(rows),
            dashboard: () => of(null),
            policy: () => of(policy()),
            stopCourse,
            savePolicy,
          },
        },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(StewardshipPage, { set: { template: '', imports: [] } });
  }

  it('stops a course with the reason the programme counts', async () => {
    configure([row()]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(StewardshipPage).componentInstance as unknown as PageInternals;

    expect(page.rows()).toHaveLength(1);

    page.stopReason = 'DeEscalated';
    page.stop(page.rows()[0]);

    expect(stopCourse).toHaveBeenCalledWith('course-1', 'DeEscalated');
  });

  it('sends the rest of the policy unchanged when one field is edited', async () => {
    configure([]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(StewardshipPage).componentInstance as unknown as PageInternals;

    page.savePolicy(policy(), { threshold: 'Restricted' });

    expect(savePolicy).toHaveBeenCalledWith({
      facilityId: null,
      authorizationThreshold: 'Restricted',
      reviewIntervalDays: 3,
      maxDurationDays: 14,
      requireIndication: false,
    });
  });
});
