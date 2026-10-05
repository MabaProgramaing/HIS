import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { CdsService } from '../cds/cds.service';
import { PharmacyAuthorizationService } from '../authorizations/authorization.service';
import { FormularyService } from '../formulary/formulary.service';
import { LocationService } from '../locations/location.service';
import { PharmacyRoutingService } from '../routing/routing.service';
import { SubstitutionService } from '../substitution/substitution.service';
import { MedicationService } from '../medications/medication.service';
import { ProductService } from '../products/product.service';
import { OrderReviewPage } from '../queue/order-review.page';
import { QueueService } from '../queue/queue.service';
import { DoseCalculation, ParameterPolicy, outcomeTone } from './dose-safety.models';
import { DoseSafetyService } from './dose-safety.service';
import { StewardshipService } from '../stewardship/stewardship.service';
import { ParameterPoliciesPage } from './parameter-policies.page';

function policy(riskClass: ParameterPolicy['riskClass'], overrides: Partial<ParameterPolicy> = {}): ParameterPolicy {
  return {
    id: null,
    facilityId: null,
    riskClass,
    maxAge: {
      weightAdultDays: 7,
      weightPaediatricDays: 1,
      creatinineDays: 3,
      hepaticDays: 30,
      paediatricUnderYears: 18,
    },
    allowStaleOverride: riskClass !== 'HighAlert' && riskClass !== 'Paediatric',
    renalMethod: 'CockcroftGault',
    scopeSource: 'BuiltIn',
    ...overrides,
  };
}

function calculation(overrides: Partial<DoseCalculation> = {}): DoseCalculation {
  return {
    id: 'calc-1',
    pharmacyOrderId: 'order-1',
    pharmacyVerificationId: null,
    calculatedAt: '2026-06-01T09:00:00Z',
    calculatedByUserId: 'user-1',
    calculatedByName: 'Pat Pharm',
    ageYears: 46,
    biologicalSex: 'Male',
    weightKg: 70,
    heightCm: 175,
    serumCreatinineMgDl: 0.905,
    bodySurfaceAreaM2: 1.84,
    inputsFresh: true,
    renalMethod: 'CockcroftGault',
    renalMethodVersion: '1976',
    renalFunctionMlMin: 101,
    dosePerKg: 14.286,
    maxDosePerKg: 10,
    dosePerKgPerDay: null,
    maxDosePerKgPerDay: 20,
    dosePerBsa: null,
    maxDosePerBsa: null,
    maxSingleDose: 2000,
    paediatricOutcome: 'Exceeded',
    concentrationMgPerMl: 4,
    totalVolumeMl: 250,
    durationMinutes: 60,
    rateMlPerHour: 250,
    notes: 'The ordered dose is above a limit.',
    ...overrides,
  };
}

interface PolicyPageInternals {
  policies(): ParameterPolicy[];
  weightDaysOf(row: ParameterPolicy): number;
  save(row: ParameterPolicy, change: Record<string, unknown>): void;
}

interface ReviewPageInternals {
  calculations(): DoseCalculation[];
  latestCalculation(): DoseCalculation | null;
  dosesPerDay: number | null;
  totalVolumeMl: number | null;
  durationMinutes: number | null;
  calculate(): void;
  recordDoseIntervention(calculation: DoseCalculation): void;
}

describe('dose safety (HIS-088)', () => {
  it('tones a check by what it concluded, and says nothing about a rule that does not exist', () => {
    expect(outcomeTone('Within')).toBe('success');
    expect(outcomeTone('Exceeded')).toBe('danger');
    // Amber, not green: a limit that could not be checked is not a limit that passed.
    expect(outcomeTone('CannotEvaluate')).toBe('warn');
    expect(outcomeTone('NotApplicable')).toBe('secondary');
  });
});

describe('ParameterPoliciesPage (HIS-088)', () => {
  let save: jest.Mock;

  function configure(rows: ParameterPolicy[]) {
    save = jest.fn().mockReturnValue(of({ id: 'policy-1' }));

    TestBed.configureTestingModule({
      imports: [ParameterPoliciesPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: DoseSafetyService,
          useValue: { parameterPolicies: () => of(rows), saveParameterPolicy: save },
        },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(ParameterPoliciesPage, { set: { template: '', imports: [] } });
  }

  it('shows each class the weight figure that class actually uses', async () => {
    configure([policy('Standard'), policy('Paediatric')]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(ParameterPoliciesPage).componentInstance as unknown as PolicyPageInternals;

    const [standard, paediatric] = page.policies();

    expect(page.weightDaysOf(standard)).toBe(7);
    expect(page.weightDaysOf(paediatric)).toBe(1);
  });

  it('sends the rest of the row unchanged when one field is edited', async () => {
    configure([policy('HighAlert', { allowStaleOverride: false })]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(ParameterPoliciesPage).componentInstance as unknown as PolicyPageInternals;

    page.save(page.policies()[0], { creatinine: 1 });

    expect(save).toHaveBeenCalledWith({
      riskClass: 'HighAlert',
      weightMaxAgeDays: 7,
      creatinineMaxAgeDays: 1,
      hepaticMaxAgeDays: 30,
      allowStaleOverride: false,
      renalMethod: 'CockcroftGault',
      facilityId: null,
    });
  });
});

describe('OrderReviewPage dose calculation card (HIS-088)', () => {
  let record: jest.Mock;
  let recordIntervention: jest.Mock;

  function configure(existing: DoseCalculation[]) {
    record = jest.fn().mockReturnValue(of(calculation({ id: 'calc-2' })));
    recordIntervention = jest.fn().mockReturnValue(of({ id: 'intervention-1' }));

    const order = {
      id: 'order-1',
      orderVersion: 1,
      status: 'PendingVerification',
      patientId: 'patient-1',
      encounterId: 'encounter-1',
      medicationConceptId: 'concept-1',
    };

    TestBed.configureTestingModule({
      imports: [OrderReviewPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: 'order-1' }) } } },
        {
          provide: QueueService,
          useValue: {
            get: () => of(order),
            versions: () => of([]),
            verificationContext: () => of(null),
            dispenses: () => of([]),
            fulfilment: () => of(null),
            returns: () => of([]),
            dispensableLots: () => of([]),
            searchStaff: () => of([]),
            recordIntervention,
          },
        },
        { provide: PharmacyAuthorizationService, useValue: { list: () => of([]) } },
        { provide: CdsService, useValue: { allergyClarifications: () => of([]) } },
        { provide: DoseSafetyService, useValue: { calculations: () => of(existing), record } },
        { provide: StewardshipService, useValue: { recordCourse: () => of({ id: 'course-1' }) } },
        { provide: MedicationService, useValue: { search: () => of([]) } },
        { provide: FormularyService, useValue: { listAlternatives: () => of([]) } },
        { provide: LocationService, useValue: { list: () => of([]) } },
        { provide: PharmacyRoutingService, useValue: { reroute: () => of(null) } },
        { provide: SubstitutionService, useValue: { acknowledgements: () => of([]), request: () => of({ id: 'a1' }), orderInterchanges: () => of([]), evaluateInterchange: () => of(null) } },
        { provide: ProductService, useValue: { list: () => of([]) } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(OrderReviewPage, { set: { template: '', imports: [] } });
  }

  it('sends the figures the order cannot state, and keeps the newest calculation in front', async () => {
    configure([calculation()]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(OrderReviewPage).componentInstance as unknown as ReviewPageInternals;

    expect(page.latestCalculation()?.id).toBe('calc-1');

    page.dosesPerDay = 2;
    page.totalVolumeMl = 250;
    page.durationMinutes = 60;
    page.calculate();

    expect(record).toHaveBeenCalledWith({
      pharmacyOrderId: 'order-1',
      dosesPerDay: 2,
      totalVolumeMl: 250,
      durationMinutes: 60,
    });

    expect(page.latestCalculation()?.id).toBe('calc-2');
    expect(page.calculations()).toHaveLength(2);
  });

  it('raises the intervention with the numbers the card just worked out', async () => {
    configure([calculation()]);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(OrderReviewPage).componentInstance as unknown as ReviewPageInternals;

    page.recordDoseIntervention(calculation());

    expect(recordIntervention).toHaveBeenCalledWith(
      expect.objectContaining({
        patientId: 'patient-1',
        pharmacyOrderId: 'order-1',
        // A renal number in hand makes this a renal adjustment rather than a bare dose change.
        interventionType: 'RenalAdjustment',
        severity: 'Significant',
      }),
      'dose-intervention-calc-1',
    );
  });
});
