import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { PatientProfilePage, toAppRoute, toIsoDate } from './patient-profile.page';
import {
  MedicationChangesSinceAdmission,
  MedicationProfileCompleteness,
  PatientMedicationProfile,
  ProfileEvent,
  ProfileEventKind,
  Provenance,
} from './patient-profile.models';
import { OutpatientPrescriptionService } from '../outpatient/outpatient.service';
import { DischargeService } from '../discharge/discharge.service';
import { ReconciliationService } from '../reconciliation/reconciliation.service';
import { PatientProfileService } from './patient-profile.service';

function event(id: string, kind: ProfileEventKind, at: string): ProfileEvent {
  return { id, kind, occurredAt: at, title: `Title ${id}`, detail: null, status: kind === 'order' ? 'Received' : 'Verified', pharmacyOrderId: 'o1', route: '/pharmacy/queue/o1' };
}

function profile(items: ProfileEvent[], totalCount = items.length, pageNumber = 1): PatientMedicationProfile {
  return {
    patientId: 'p1',
    patientName: 'Test Patient',
    patientMrn: 'MRN-1',
    dateOfBirth: '1990-01-01',
    flags: { activeAllergies: ['Penicillin (Severe)'], activeAlerts: [], highAlertMedications: [], controlledMedications: ['Morphine'], restrictedAntimicrobials: [], decisionSupportUnavailable: true },
    parameters: { ageYears: 36, isPaediatric: false, biologicalSex: 'Male', weightKg: null, heightCm: null, bodySurfaceAreaM2: null, estimatedCreatinineClearanceMlMin: null, parameters: [], hepaticFlags: [], verificationBlocked: false, blockingReasons: [], policy: { weightAdultDays: 7, weightPaediatricDays: 1, creatinineDays: 3, hepaticDays: 30 } as never },
    pendingOrders: [],
    timeline: { items, totalCount, pageNumber, pageSize: 2 },
    kinds: ['order', 'verification'],
    generatedAt: '2026-06-10T08:00:00Z',
  };
}

const PROVENANCE: Provenance = {
  source: 'Allergy record',
  recordedBy: 'Pat Pharm',
  recordedAt: '2026-06-08T09:00:00Z',
  ageDays: 2,
  isUnverified: false,
};

function completeness(): MedicationProfileCompleteness {
  return {
    patientId: 'p1',
    encounterId: 'e1',
    admittedAt: '2026-06-08T08:00:00Z',
    homeMedications: [],
    currentMedications: [],
    allergies: [],
    labs: [],
    administrations: [],
    // Two chart rows, one dose: the correction is a second row, never a second dose.
    dosesGiven: 1,
    administrationRowsRead: 2,
    gaps: [{ section: 'HomeMedications', message: 'No home medication list has been recorded for this patient.' }],
    generatedAt: '2026-06-10T12:00:00Z',
  };
}

function changes(): MedicationChangesSinceAdmission {
  return {
    patientId: 'p1',
    encounterId: 'e1',
    admittedAt: '2026-06-08T08:00:00Z',
    changes: [
      {
        medicationName: 'Atenolol',
        kind: 'Stopped',
        atHome: null,
        now: null,
        decision: 'Continue',
        transition: 'Admission',
        decidedAt: '2026-06-08T10:00:00Z',
        decidedBy: 'Pat Pharm',
        decisionNotes: null,
        decisionWasAmended: false,
        discrepancy: 'Recorded as continued at admission, but no active inpatient order exists.',
      },
      {
        medicationName: 'Morphine',
        kind: 'StartedInHospital',
        atHome: null,
        now: null,
        decision: null,
        transition: null,
        decidedAt: null,
        decidedBy: null,
        decisionNotes: null,
        decisionWasAmended: false,
        discrepancy: null,
      },
    ],
    unreconciledCount: 0,
    discrepancyCount: 1,
    generatedAt: '2026-06-10T12:00:00Z',
  };
}

type PageInternals = {
  profile: () => PatientMedicationProfile | null;
  entries: () => { id: string; kind: string; route?: string | null; status?: string | null; tone?: string }[];
  toggleKind: (k: ProfileEventKind) => void;
  setDates: (from: Date | null, to: Date | null) => void;
  clearFilters: () => void;
  loadMore: () => void;
  loadError: () => boolean;
  breakGlassRequired: () => boolean;
  load: () => void;
  completeness: () => MedicationProfileCompleteness | null;
  changes: () => MedicationChangesSinceAdmission | null;
  provenanceLabel: (p: Provenance) => string;
  doseCountLabel: (c: MedicationProfileCompleteness) => string;
  changeTone: (c: { kind: string; discrepancy: string | null }) => string;
};

/**
 * The patient profile (HIS-065) with the template stubbed out: the route's patient is read once,
 * kind chips and dates go back to the server as filters (page 1 again), "load more" appends the
 * next page, server routes become router links, and the event kinds are drawn with their tone.
 */
describe('PatientProfilePage', () => {
  const service = { profile: jest.fn(), completeness: jest.fn(), changesSinceAdmission: jest.fn() };

  function create(): PageInternals {
    TestBed.configureTestingModule({
      imports: [PatientProfilePage],
      providers: [
        provideRouter([]),
        { provide: PatientProfileService, useValue: service },
        { provide: OutpatientPrescriptionService, useValue: { prescriptions: () => of([]) } },
        { provide: ReconciliationService, useValue: { forPatient: () => of([]) } },
        { provide: DischargeService, useValue: { forPatient: () => of([]) } },
        { provide: TranslateService, useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) } },
        { provide: ActivatedRoute, useValue: { paramMap: of(convertToParamMap({ id: 'p1' })), snapshot: { queryParamMap: convertToParamMap({}) } } },
      ],
    });
    TestBed.overrideComponent(PatientProfilePage, { set: { template: '', imports: [] } });
    const fixture = TestBed.createComponent(PatientProfilePage);
    fixture.detectChanges();
    return fixture.componentInstance as unknown as PageInternals;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    service.profile.mockReturnValue(of(profile([event('e1', 'verification', '2026-06-10T07:00:00Z'), event('e2', 'order', '2026-06-09T09:00:00Z')], 3)));
    service.completeness.mockReturnValue(of(completeness()));
    service.changesSinceAdmission.mockReturnValue(of(changes()));
  });

  it('reads the patient from the route and draws the timeline with kind tones and in-app routes', () => {
    const page = create();

    expect(service.profile).toHaveBeenCalledWith('p1', { kinds: [], fromDate: null, toDate: null, pageNumber: 1 });
    expect(page.profile()?.patientName).toBe('Test Patient');
    const entries = page.entries();
    expect(entries.map((e) => e.id)).toEqual(['e1', 'e2']);
    expect(entries[0].tone).toBe('success');
    expect(entries[0].route).toBe('/queue/o1');
    expect(entries[1].status).toBe('Received'); // the stub returns keys, so the raw status stands in
  });

  it('sends kind and date filters to the server from page one, and clears them', () => {
    const page = create();

    page.toggleKind('order');
    expect(service.profile).toHaveBeenLastCalledWith('p1', { kinds: ['order'], fromDate: null, toDate: null, pageNumber: 1 });

    page.setDates(new Date(2026, 5, 9), null);
    expect(service.profile).toHaveBeenLastCalledWith('p1', { kinds: ['order'], fromDate: '2026-06-09', toDate: null, pageNumber: 1 });

    page.clearFilters();
    expect(service.profile).toHaveBeenLastCalledWith('p1', { kinds: [], fromDate: null, toDate: null, pageNumber: 1 });
    expect(toIsoDate(null)).toBeNull();
    expect(toAppRoute('/pharmacy/interventions')).toBe('/interventions');
  });

  it('appends the next page on load more and starts over on a new filter', () => {
    const page = create();
    service.profile.mockReturnValue(of(profile([event('e3', 'order', '2026-06-01T09:00:00Z')], 3, 2)));

    page.loadMore();

    expect(service.profile).toHaveBeenLastCalledWith('p1', expect.objectContaining({ pageNumber: 2 }));
    expect(page.entries().map((e) => e.id)).toEqual(['e1', 'e2', 'e3']);

    page.toggleKind('order');
    expect(page.entries().map((e) => e.id)).toEqual(['e3']);
  });

  // ---- §18 completeness and the admission delta (HIS-127) ------------------------------------

  it('reads completeness and the admission delta, and names what nobody recorded', () => {
    const page = create();

    expect(service.completeness).toHaveBeenCalledWith('p1');
    expect(service.changesSinceAdmission).toHaveBeenCalledWith('p1');

    expect(page.completeness()?.gaps[0].section).toBe('HomeMedications');
    expect(page.changes()?.discrepancyCount).toBe(1);
  });

  it('shows doses beside chart rows, so a correction is visible rather than counted twice', () => {
    const page = create();

    // The label carries both numbers: the stub returns keys, so the parameters are what matter.
    expect(page.doseCountLabel(completeness())).toBe('profile.completeness.doseCount');
    expect(page.completeness()?.dosesGiven).toBe(1);
    expect(page.completeness()?.administrationRowsRead).toBe(2);
  });

  it('draws a row whose decision disagrees with the chart as the loud one', () => {
    const page = create();
    const rows = page.changes()?.changes ?? [];

    expect(page.changeTone(rows[0])).toBe('danger'); // the discrepancy wins over its kind
    expect(page.changeTone(rows[1])).toBe('info');
  });

  it('says where a figure came from, who recorded it and how old it is', () => {
    const page = create();

    const label = page.provenanceLabel(PROVENANCE);
    expect(label).toContain('Allergy record');
    expect(label).toContain('Pat Pharm');
    expect(label).toContain('profile.completeness.ageDays');

    // No timestamp is a different statement from "it is new", and says so.
    expect(page.provenanceLabel({ ...PROVENANCE, ageDays: null })).toContain('profile.completeness.noTimestamp');
    expect(page.provenanceLabel({ ...PROVENANCE, isUnverified: true })).toContain('profile.completeness.unverified');
  });

  it('keeps the rest of the chart when the new sections cannot be read', () => {
    service.completeness.mockReturnValue(throwError(() => new Error('forbidden')));
    service.changesSinceAdmission.mockReturnValue(throwError(() => new Error('forbidden')));

    const page = create();

    expect(page.completeness()).toBeNull();
    expect(page.changes()).toBeNull();
    expect(page.loadError()).toBe(false); // the profile itself still loaded
    expect(page.profile()?.patientName).toBe('Test Patient');
  });

  it('says so when the profile cannot be loaded', () => {
    service.profile.mockReturnValue(throwError(() => new Error('down')));
    const page = create();
    expect(page.loadError()).toBe(true);
  });

  it('asks for a break-glass reason instead of a retry when the server requires one, then reads again', () => {
    service.profile.mockReturnValue(
      throwError(() => ({ status: 403, title: 'Pharmacy.BreakGlassRequired', detail: 'This patient has no pharmacy order.' })),
    );
    const page = create();
    expect(page.breakGlassRequired()).toBe(true);
    expect(page.loadError()).toBe(false);

    service.profile.mockReturnValue(of(profile([event('e1', 'order', '2026-06-10T07:00:00Z')])));
    page.load();
    expect(page.breakGlassRequired()).toBe(false);
    expect(page.entries().map((e) => e.id)).toEqual(['e1']);
  });
});
