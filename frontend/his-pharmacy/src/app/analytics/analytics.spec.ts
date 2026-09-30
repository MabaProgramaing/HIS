import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { LocationService } from '../locations/location.service';
import { PharmacyStaffMember } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyAnalyticsPage } from './analytics.page';
import {
  OutpatientTurnaroundReport,
  TurnaroundPercentileReport,
  TurnaroundStep,
  turnaroundStepKey,
} from './analytics.models';
import { AnalyticsService } from './analytics.service';

function step(overrides: Partial<TurnaroundStep> = {}): TurnaroundStep {
  return {
    step: 'Verification',
    count: 400,
    meanMinutes: 22.5,
    p50Minutes: 18,
    p90Minutes: 41,
    p99Minutes: 96,
    withinTargetCount: 370,
    targetMinutes: 60,
    ...overrides,
  };
}

const percentiles: TurnaroundPercentileReport = {
  fromDate: '2026-05-01',
  toDate: '2026-05-31',
  ordersReceived: 420,
  steps: [step(), step({ step: 'Dispense', count: 0, meanMinutes: null, p50Minutes: null, p90Minutes: null, p99Minutes: null, withinTargetCount: 0 })],
};

const outpatient: OutpatientTurnaroundReport = {
  fromDate: '2026-05-01',
  toDate: '2026-05-31',
  prescriptionsReceived: 120,
  prescriptionsFilled: 110,
  prescriptionsCollected: 95,
  steps: [
    step({ step: 'ReceivedToFill', targetMinutes: 30 }),
    step({ step: 'FillToCollection', targetMinutes: 30 }),
    step({ step: 'ReceivedToCollection', targetMinutes: 30 }),
  ],
};

describe('turnaroundStepKey (HIS-169)', () => {
  it('names every step the backend emits, and each label states its anchor', () => {
    // The point of the map: a chart that silently means something narrower than its title is the same
    // defect class as a comment nothing enforces. "ReceivedToFill" is NOT "written to filled".
    expect(turnaroundStepKey('Verification')).toBe('analytics.steps.verification');
    expect(turnaroundStepKey('Dispense')).toBe('analytics.steps.dispense');
    expect(turnaroundStepKey('ReceivedToFill')).toBe('analytics.steps.receivedToFill');
    expect(turnaroundStepKey('FillToCollection')).toBe('analytics.steps.fillToCollection');
    expect(turnaroundStepKey('ReceivedToCollection')).toBe('analytics.steps.receivedToCollection');
  });

  it('falls back to the raw step name rather than rendering nothing', () => {
    // If the backend adds a step, the table shows its name until somebody adds a label -- which is
    // ugly and visible, rather than blank and invisible.
    expect(turnaroundStepKey('SomethingNew')).toBe('SomethingNew');
  });
});

describe('PharmacyAnalyticsPage (HIS-169 extension)', () => {
  const staff: PharmacyStaffMember = { id: 'pharm-1', name: 'Pat Pharm', username: 'ppharm' };

  const analyticsService = {
    operational: jest.fn(() => of(null)),
    safety: jest.fn(() => of(null)),
    consumption: jest.fn(() => of(null)),
    consumptionBy: jest.fn(() => of(null)),
    consumptionDrill: jest.fn(() => of(null)),
    movers: jest.fn(() => of(null)),
    stockOuts: jest.fn(() => of(null)),
    recallExposure: jest.fn(() => of(null)),
    dispenseRegister: jest.fn(() => of([])),
    turnaround: jest.fn(() => of(null)),
    turnaroundPercentiles: jest.fn(() => of(percentiles)),
    outpatientTurnaround: jest.fn(() => of(outpatient)),
    workload: jest.fn(() => of([])),
  };

  beforeEach(async () => {
    Object.values(analyticsService).forEach((fn) => fn.mockClear());

    await TestBed.configureTestingModule({
      imports: [PharmacyAnalyticsPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AnalyticsService, useValue: analyticsService },
        { provide: LocationService, useValue: { list: () => of([]) } },
        { provide: QueueService, useValue: { searchStaff: () => of([staff]) } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    })
      .overrideComponent(PharmacyAnalyticsPage, { set: { template: '', imports: [] } })
      .compileComponents();
  });

  it('reads both new endpoints on open, beside the mean-based report that was already there', () => {
    TestBed.createComponent(PharmacyAnalyticsPage);

    expect(analyticsService.turnaround).toHaveBeenCalled();
    expect(analyticsService.turnaroundPercentiles).toHaveBeenCalled();
    expect(analyticsService.outpatientTurnaround).toHaveBeenCalled();
  });

  it('shows an em dash for a step with nothing measured, never a zero', () => {
    // No measurement is not a fast one. A nought in a p99 column would read as the best possible
    // service rather than as the absence of evidence.
    const fixture = TestBed.createComponent(PharmacyAnalyticsPage);
    const component = fixture.componentInstance as unknown as { minutes: (value: number | null) => string };

    expect(component.minutes(null)).toBe('—');
    expect(component.minutes(0)).toBe('0');
    expect(component.minutes(18)).toBe('18');
  });

  it('narrows the distribution to one pharmacist without re-reading the other eight figures', () => {
    const fixture = TestBed.createComponent(PharmacyAnalyticsPage);
    const component = fixture.componentInstance as unknown as {
      onPharmacistChange: (staff: PharmacyStaffMember | null) => void;
    };

    const outpatientCallsBefore = analyticsService.outpatientTurnaround.mock.calls.length;

    component.onPharmacistChange(staff);

    expect(analyticsService.turnaroundPercentiles).toHaveBeenLastCalledWith(
      expect.objectContaining({ pharmacistUserId: 'pharm-1' }),
    );

    // Changing one control must not re-read the whole page.
    expect(analyticsService.outpatientTurnaround.mock.calls.length).toBe(outpatientCallsBefore);
  });

  it('sends the two workload filters the endpoint has always accepted', () => {
    // The gap this task closed: the query took pharmacyLocationId and userId, and the page sent
    // neither, so the filters existed and could not be used.
    const fixture = TestBed.createComponent(PharmacyAnalyticsPage);
    const component = fixture.componentInstance as unknown as {
      onWorkloadLocationChange: (id: string | null) => void;
      onWorkloadStaffChange: (staff: PharmacyStaffMember | null) => void;
    };

    component.onWorkloadLocationChange('loc-7');

    expect(analyticsService.workload).toHaveBeenLastCalledWith(
      expect.objectContaining({ pharmacyLocationId: 'loc-7', userId: null }),
    );

    component.onWorkloadStaffChange(staff);

    expect(analyticsService.workload).toHaveBeenLastCalledWith(
      expect.objectContaining({ pharmacyLocationId: 'loc-7', userId: 'pharm-1' }),
    );
  });

  it('clears a workload filter back to unfiltered rather than to an empty string', () => {
    // A cleared p-select gives null; sending '' would be a filter nobody matches.
    const fixture = TestBed.createComponent(PharmacyAnalyticsPage);
    const component = fixture.componentInstance as unknown as {
      onWorkloadLocationChange: (id: string | null) => void;
    };

    component.onWorkloadLocationChange('loc-7');
    component.onWorkloadLocationChange(null);

    expect(analyticsService.workload).toHaveBeenLastCalledWith(
      expect.objectContaining({ pharmacyLocationId: null }),
    );
  });

  it('keeps the outpatient journey separate from the order turnaround', () => {
    // Three counts that an order-level report does not have, and the last step -- the wait at the
    // counter -- is the one no order-level figure measures at all.
    const fixture = TestBed.createComponent(PharmacyAnalyticsPage);
    const component = fixture.componentInstance as unknown as {
      outpatient: () => OutpatientTurnaroundReport | null;
      percentiles: () => TurnaroundPercentileReport | null;
    };

    expect(component.outpatient()?.steps.map((s) => s.step)).toEqual([
      'ReceivedToFill',
      'FillToCollection',
      'ReceivedToCollection',
    ]);

    expect(component.percentiles()?.steps.map((s) => s.step)).toEqual(['Verification', 'Dispense']);
  });
});
