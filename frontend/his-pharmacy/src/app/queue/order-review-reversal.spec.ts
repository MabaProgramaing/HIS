import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { OrderReviewPage } from './order-review.page';
import { isDispenseReversible, isReversalReasonValid } from './dispense-reversal';
import { Dispense, DispenseReversal, PharmacyStaffMember, ReverseDispenseRequest, VerificationContext } from './queue.models';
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

function dispense(overrides: Partial<Dispense> = {}): Dispense {
  return {
    id: 'd1',
    number: 'DISP-2026-000001',
    pharmacyOrderId: 'order-1',
    patientId: 'patient',
    patientName: 'Test Patient',
    patientMrn: 'MRN-1',
    pharmacyLocationId: 'loc',
    pharmacyLocationName: 'Outpatient',
    status: 'Finalized',
    dispensedByUserId: 'pharmacist',
    dispensedByName: 'Pat Pharm',
    checkedByUserId: null,
    checkedByName: null,
    finalizedAt: '2026-06-01T08:00:00Z',
    notes: null,
    stockCommitError: null,
    reversalOfDispenseId: null,
    reversedAt: null,
    reversedByUserId: null,
    reversedByName: null,
    reversalWitnessUserId: null,
    reversalWitnessName: null,
    reversalReason: null,
    lines: [],
    ...overrides,
  };
}

function context(isControlled: boolean): VerificationContext {
  return {
    pharmacyOrderId: 'order-1',
    orderVersion: 1,
    patientId: 'patient',
    patientName: 'Test Patient',
    patientMrn: 'MRN-1',
    dateOfBirth: '1980-01-01',
    medicationDisplay: isControlled ? 'Morphine 10 mg' : 'Amoxicillin 500 mg',
    medicationConceptId: 'concept',
    isControlled,
    isHighAlert: false,
    isHazardous: false,
    requiresRenalAdjustment: false,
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
    patientParameters: {
      ageYears: 46,
      isPaediatric: false,
      biologicalSex: 'Male',
      weightKg: 70,
      heightCm: 175,
      bodySurfaceAreaM2: 1.84,
      estimatedCreatinineClearanceMlMin: 101,
      parameters: [],
      hepaticFlags: [],
      verificationBlocked: false,
      blockingReasons: [],
      policy: { weightAdultDays: 7, weightPaediatricDays: 1, creatinineDays: 3, hepaticDays: 30, paediatricUnderYears: 18 },
    },
  };
}

const reversal: DispenseReversal = {
  dispenseId: 'd1',
  number: 'DISP-2026-000001',
  reversedAt: '2026-06-01T10:00:00Z',
  reversedByUserId: 'pharmacist',
  witnessUserId: null,
  reason: 'Wrong patient',
  restoredQuantity: 20,
  controlledEntriesPosted: 0,
  lines: [],
};

type PageInternals = {
  dispenses: () => Dispense[];
  reversalVisible: () => boolean;
  reversalReason: { set: (value: string) => void };
  reversalWitness: { set: (value: PharmacyStaffMember | null) => void };
  reversalNeedsWitness: () => boolean;
  canSubmitReversal: () => boolean;
  reversalError: () => string | null;
  reversing: () => boolean;
  openReversal: (dispense: Dispense) => void;
  reverseDispense: () => void;
};

describe('OrderReviewPage reverse as a correction (HIS-056)', () => {
  const reverseDispense = jest.fn();
  const dispenses = jest.fn();
  const success = jest.fn();
  const reroute = jest.fn();
  const requestAck = jest.fn();
  const evaluateInterchange = jest.fn();
  const applyInterchange = jest.fn();

  function configure(isControlled: boolean, outcome: 'ok' | 'refused' = 'ok'): void {
    reverseDispense.mockReset().mockReturnValue(
      outcome === 'ok'
        ? of(reversal)
        : throwError(() => ({ error: { title: 'Dispense.ReversalWindowExpired', detail: 'window expired' } })),
    );
    dispenses.mockReset().mockReturnValue(of([dispense()]));
    success.mockReset();

    const order = { id: 'order-1', orderVersion: 1, status: 'Dispensed', patientId: 'patient' };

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
            verificationContext: () => of(context(isControlled)),
            dispenses,
            fulfilment: () => of(null),
            returns: () => of([]),
            dispensableLots: () => of([]),
            searchStaff: () => of([]),
            verify: jest.fn(),
            reverseDispense,
          },
        },
        { provide: PharmacyAuthorizationService, useValue: { list: () => of([]) } },
        { provide: CdsService, useValue: { allergyClarifications: () => of([]) } },
        { provide: DoseSafetyService, useValue: { calculations: () => of([]), record: () => of(null) } },
        { provide: StewardshipService, useValue: { recordCourse: () => of({ id: 'course-1' }) } },
        { provide: MedicationService, useValue: { search: () => of([]) } },
        { provide: FormularyService, useValue: { listAlternatives: () => of([]) } },
        { provide: LocationService, useValue: { list: () => of([]) } },
        { provide: PharmacyRoutingService, useValue: { reroute } },
        { provide: SubstitutionService, useValue: { acknowledgements: () => of([]), request: requestAck, orderInterchanges: () => of([]), evaluateInterchange, applyInterchange } },
        { provide: ProductService, useValue: { list: () => of([]) } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(OrderReviewPage, { set: { template: '', imports: [] } });
  }

  it('helpers: only a finalized dispense is reversible, and a reason must be real', () => {
    expect(isDispenseReversible({ status: 'Finalized' })).toBe(true);
    expect(isDispenseReversible({ status: 'PartiallyFinalized' })).toBe(true);
    expect(isDispenseReversible({ status: 'Reversed' })).toBe(false);
    expect(isDispenseReversible({ status: 'Draft' })).toBe(false);
    expect(isReversalReasonValid('   ')).toBe(false);
    expect(isReversalReasonValid('Wrong patient')).toBe(true);
    expect(isReversalReasonValid('x'.repeat(501))).toBe(false);
  });

  it('sends the reason without a witness for ordinary medication and reloads on success', async () => {
    configure(false);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(OrderReviewPage).componentInstance as unknown as PageInternals;

    const [row] = page.dispenses();
    // The rule itself is asserted above and lives in dispense-reversal.ts; the page no longer
    // wraps it, because the only markup that called the wrapper moved into the history table.
    expect(isDispenseReversible(row)).toBe(true);

    page.openReversal(row);
    expect(page.reversalVisible()).toBe(true);
    expect(page.reversalNeedsWitness()).toBe(false);
    expect(page.canSubmitReversal()).toBe(false);

    page.reversalReason.set('  Wrong patient ');
    expect(page.canSubmitReversal()).toBe(true);

    const loadsBefore = dispenses.mock.calls.length;
    page.reverseDispense();

    expect(reverseDispense).toHaveBeenCalledWith('d1', { reason: 'Wrong patient', witnessUserId: null } satisfies ReverseDispenseRequest);
    expect(success).toHaveBeenCalledWith('reversal.done');
    expect(page.reversalVisible()).toBe(false);
    expect(dispenses.mock.calls.length).toBeGreaterThan(loadsBefore);
  });

  it('requires a witness for controlled medication and sends it', async () => {
    configure(true);
    await TestBed.compileComponents();
    const page = TestBed.createComponent(OrderReviewPage).componentInstance as unknown as PageInternals;

    page.openReversal(page.dispenses()[0]);
    page.reversalReason.set('Wrong strength');

    expect(page.reversalNeedsWitness()).toBe(true);
    expect(page.canSubmitReversal()).toBe(false);

    page.reverseDispense();
    expect(reverseDispense).not.toHaveBeenCalled();

    page.reversalWitness.set({ id: 'witness', name: 'Wit Ness', username: 'witness' });
    expect(page.canSubmitReversal()).toBe(true);

    page.reverseDispense();
    expect(reverseDispense).toHaveBeenCalledWith('d1', { reason: 'Wrong strength', witnessUserId: 'witness' });
  });

  it('shows the server refusal in the dialog and keeps it open', async () => {
    configure(false, 'refused');
    await TestBed.compileComponents();
    const page = TestBed.createComponent(OrderReviewPage).componentInstance as unknown as PageInternals;

    page.openReversal(page.dispenses()[0]);
    page.reversalReason.set('Wrong patient');
    page.reverseDispense();

    expect(page.reversalError()).toBe('window expired');
    expect(page.reversalVisible()).toBe(true);
    expect(page.reversing()).toBe(false);
  });

  it('re-routes an order by the rules and shows the engine reason', async () => {
    configure(false);
    reroute.mockReset().mockReturnValue(
      of({ pharmacyLocationId: 'loc-2', pharmacyLocationName: 'Satellite', routingRuleId: 'r1', routingRuleName: 'All to satellite', reason: 'Rule 10: All to satellite', wasAfterHoursFallback: false }),
    );
    await TestBed.compileComponents();
    const page = TestBed.createComponent(OrderReviewPage).componentInstance as unknown as {
      reroute(): void;
      rerouteOutcome(): { reason: string } | null;
      isClosed(status: string): boolean;
    };

    page.reroute();

    expect(reroute).toHaveBeenCalledWith('order-1');
    expect(page.rerouteOutcome()?.reason).toBe('Rule 10: All to satellite');
    expect(success).toHaveBeenCalledWith('review.reroutedToast');
    expect(page.isClosed('Dispensed')).toBe(true);
    expect(page.isClosed('Received')).toBe(false);
  });

  it('asks the prescriber for a substitution instead of taking a typed approver, and reads the answer', async () => {
    configure(false);
    requestAck.mockReset().mockReturnValue(of({ id: 'ack-1' }));
    await TestBed.compileComponents();
    const page = TestBed.createComponent(OrderReviewPage).componentInstance as unknown as {
      requestAcknowledgement(conceptId: string): void;
      acknowledgements: { set(v: unknown[]): void };
      acknowledgementFor(conceptId: string): { status: string } | null;
    };

    page.requestAcknowledgement('alt-concept');
    expect(requestAck).toHaveBeenCalledWith('order-1', 'alt-concept', null);
    expect(success).toHaveBeenCalledWith('review.askedPrescriberToast');

    page.acknowledgements.set([
      { id: 'a2', proposedConceptId: 'alt-concept', status: 'Acknowledged', requestedAt: '2026-10-05T05:00:00Z' },
    ]);
    expect(page.acknowledgementFor('alt-concept')?.status).toBe('Acknowledged');
    expect(page.acknowledgementFor('other')).toBeNull();
  });

  it('records an interchange outside protocol only with a reason, and reloads what was recorded', async () => {
    configure(false);
    applyInterchange.mockReset().mockReturnValue(of({ id: 'ia-1' }));
    await TestBed.compileComponents();
    const page = TestBed.createComponent(OrderReviewPage).componentInstance as unknown as {
      outsideProtocolReason: { set(v: string): void };
      applyInterchange(conceptId: string): void;
    };

    page.outsideProtocolReason.set('  Patient is 17 and the consultant agreed on the ward round  ');
    page.applyInterchange('swap');

    expect(applyInterchange).toHaveBeenCalledWith('order-1', 'swap', null, 'Patient is 17 and the consultant agreed on the ward round');
    expect(success).toHaveBeenCalledWith('interchange.recordedToast');
  });
});
