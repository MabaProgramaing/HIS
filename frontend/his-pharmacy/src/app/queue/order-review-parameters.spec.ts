import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { OrderReviewPage } from './order-review.page';
import { ageInDays, freshnessTone, isBlockingFreshness } from './patient-parameters';
import { PatientParameter, PatientParameters, VerificationContext, VerifyOrderRequest } from './queue.models';
import { CdsService } from '../cds/cds.service';
import { DoseSafetyService } from '../dose-safety/dose-safety.service';
import { StewardshipService } from '../stewardship/stewardship.service';
import { PharmacyAuthorizationService } from '../authorizations/authorization.service';
import { QueueService } from './queue.service';
import { MedicationService } from '../medications/medication.service';
import { FormularyService } from '../formulary/formulary.service';
import { LocationService } from '../locations/location.service';
import { PharmacyRoutingService } from '../routing/routing.service';
import { SubstitutionService } from '../substitution/substitution.service';
import { ProductService } from '../products/product.service';

function parameter(kind: PatientParameter['kind'], freshness: PatientParameter['freshness'], required: boolean, ageDays = 1): PatientParameter {
  return {
    kind,
    value: freshness === 'Missing' ? null : 70,
    unit: 'kg',
    source: 'Vital signs',
    measuredAt: freshness === 'Missing' ? null : new Date(Date.now() - ageDays * 86_400_000).toISOString(),
    maxAgeDays: 7,
    freshness,
    required,
  };
}

function parameters(blocked: boolean): PatientParameters {
  return {
    ageYears: 46,
    isPaediatric: false,
    biologicalSex: 'Male',
    weightKg: 70,
    heightCm: 175,
    bodySurfaceAreaM2: 1.84,
    estimatedCreatinineClearanceMlMin: blocked ? null : 101,
    parameters: [
      parameter('Weight', 'Fresh', true),
      parameter('Height', 'Fresh', false),
      parameter('Creatinine', blocked ? 'Stale' : 'Fresh', true, blocked ? 5 : 1),
      parameter('HepaticFunction', 'Missing', false),
    ],
    hepaticFlags: [],
    verificationBlocked: blocked,
    blockingReasons: blocked ? ['Renal function (creatinine) is 5 days old; the limit is 3.'] : [],
    policy: { weightAdultDays: 7, weightPaediatricDays: 1, creatinineDays: 3, hepaticDays: 30, paediatricUnderYears: 18 },
  };
}

function context(blocked: boolean): VerificationContext {
  return {
    pharmacyOrderId: 'order-1',
    orderVersion: 1,
    patientId: 'patient',
    patientName: 'Test Patient',
    patientMrn: 'MRN-1',
    dateOfBirth: '1980-01-01',
    medicationDisplay: 'Vancomycin 1 g',
    medicationConceptId: 'concept',
    isControlled: false,
    isHighAlert: false,
    isHazardous: false,
    requiresRenalAdjustment: true,
    requiresHepaticAdjustment: false,
    lasaGroupItemId: null,
    lasaSiblings: [],
    antimicrobialLevel: 'NotAntimicrobial',
    formularyStatus: null,
    requiresFormularyApproval: false,
    activeAllergies: [],
    otherActiveMedications: [],
    decisionSupportFindings: [],
    decisionSupportUnavailable: false,
    latestVerification: null,
    openClarifications: [],
    patientParameters: parameters(blocked),
  };
}

type PageInternals = {
  context: () => VerificationContext | null;
  staleOverrideReason: () => string | null;
  staleOverrideDraft: { set: (value: string) => void };
  armStaleOverride: () => void;
  verify: () => void;
  verifyError: () => string | null;
  parameterAgeLabel: (parameter: PatientParameter) => string;
};

describe('OrderReviewPage patient parameters (HIS-055)', () => {
  const verify = jest.fn();

  function configure(blocked: boolean, verifyResult: 'ok' | 'stale' = 'ok'): void {
    verify.mockReset();
    verify.mockReturnValue(
      verifyResult === 'ok'
        ? of({ id: 'verification' })
        : // The AppError errorInterceptor actually throws: title and detail are top level. This mock
          // used to nest them under .error -- the raw HttpErrorResponse shape, which never reaches a
          // page -- so the spec and the page agreed with each other and both disagreed with the
          // server, and the stale-parameter branch could not fire in production (HIS-128).
          throwError(() => ({
            status: 422,
            title: 'PharmacyVerification.ParametersStale',
            detail: 'stale creatinine',
            correlationId: null,
          })),
    );

    const order = { id: 'order-1', orderVersion: 1, status: 'PendingVerification', patientId: 'patient' };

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
            verificationContext: () => of(context(blocked)),
            dispenses: () => of([]),
            fulfilment: () => of(null),
            returns: () => of([]),
            dispensableLots: () => of([]),
            searchStaff: () => of([]),
            verify,
          },
        },
        { provide: PharmacyAuthorizationService, useValue: { list: () => of([]) } },
        { provide: CdsService, useValue: { allergyClarifications: () => of([]) } },
        { provide: DoseSafetyService, useValue: { calculations: () => of([]), record: () => of(null) } },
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

  it('helpers: tone by freshness, age in days, blocking rule', () => {
    expect(freshnessTone({ freshness: 'Fresh', required: true })).toBe('success');
    expect(freshnessTone({ freshness: 'Stale', required: true })).toBe('warn');
    expect(freshnessTone({ freshness: 'Missing', required: true })).toBe('danger');
    expect(freshnessTone({ freshness: 'Stale', required: false })).toBe('secondary');
    expect(ageInDays(null)).toBeNull();
    expect(ageInDays(new Date(Date.now() - 3.5 * 86_400_000).toISOString())).toBe(3);
    expect(isBlockingFreshness('Stale', true)).toBe(true);
    expect(isBlockingFreshness('Stale', false)).toBe(false);
  });

  it('sends the armed override with the verification and clears it afterwards', async () => {
    configure(true);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(OrderReviewPage).componentInstance as unknown as PageInternals;

    expect(page.context()?.patientParameters.verificationBlocked).toBe(true);

    page.staleOverrideDraft.set('short');
    page.armStaleOverride();
    expect(page.staleOverrideReason()).toBeNull();

    page.staleOverrideDraft.set('Nephrology reviewed today; repeat creatinine pending');
    page.armStaleOverride();
    expect(page.staleOverrideReason()).toBe('Nephrology reviewed today; repeat creatinine pending');

    page.verify();

    const request = verify.mock.calls[0][0] as VerifyOrderRequest;
    expect(request.overrideStaleParameters).toBe(true);
    expect(request.staleParameterOverrideReason).toBe('Nephrology reviewed today; repeat creatinine pending');
    expect(page.staleOverrideReason()).toBeNull();
  });

  it('shows the server refusal as the block message', async () => {
    configure(true, 'stale');
    await TestBed.compileComponents();
    const page = TestBed.createComponent(OrderReviewPage).componentInstance as unknown as PageInternals;

    page.verify();

    const request = verify.mock.calls[0][0] as VerifyOrderRequest;
    expect(request.overrideStaleParameters).toBe(false);
    expect(page.verifyError()).toBe('stale creatinine');
  });

  it('labels a parameter by its freshness and age', async () => {
    configure(false);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(OrderReviewPage).componentInstance as unknown as PageInternals;

    expect(page.parameterAgeLabel(parameter('Weight', 'Missing', true))).toBe('parameters.missing');
    expect(page.parameterAgeLabel(parameter('Weight', 'Fresh', true, 2))).toBe('parameters.ageFresh');
    expect(page.parameterAgeLabel(parameter('Creatinine', 'Stale', true, 5))).toBe('parameters.ageStale');
  });
});
