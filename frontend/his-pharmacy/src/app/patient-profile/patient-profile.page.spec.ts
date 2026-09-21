import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { PatientProfilePage, toAppRoute, toIsoDate } from './patient-profile.page';
import { PatientMedicationProfile, ProfileEvent, ProfileEventKind } from './patient-profile.models';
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

type PageInternals = {
  profile: () => PatientMedicationProfile | null;
  entries: () => { id: string; kind: string; route?: string | null; status?: string | null; tone?: string }[];
  toggleKind: (k: ProfileEventKind) => void;
  setDates: (from: Date | null, to: Date | null) => void;
  clearFilters: () => void;
  loadMore: () => void;
  loadError: () => boolean;
};

/**
 * The patient profile (HIS-065) with the template stubbed out: the route's patient is read once,
 * kind chips and dates go back to the server as filters (page 1 again), "load more" appends the
 * next page, server routes become router links, and the event kinds are drawn with their tone.
 */
describe('PatientProfilePage', () => {
  const service = { profile: jest.fn() };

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

  it('says so when the profile cannot be loaded', () => {
    service.profile.mockReturnValue(throwError(() => new Error('down')));
    const page = create();
    expect(page.loadError()).toBe(true);
  });
});
