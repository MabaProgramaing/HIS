import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { PharmacyReferenceService } from '../shared/pharmacy-reference.service';
import {
  ReconciliationItem,
  ReconciliationReview,
  actionTone,
  confidenceFor,
  needsAReason,
  needsThePrescriber,
} from './reconciliation.models';
import { ReconciliationPage } from './reconciliation.page';
import { ReconciliationService } from './reconciliation.service';

function item(overrides: Partial<ReconciliationItem> = {}): ReconciliationItem {
  return {
    id: 'item-1',
    medicationOrderId: 'order-1',
    pharmacyOrderId: 'pharmacy-order-1',
    medicationReconciliationId: 'emr-1',
    medicationDisplay: 'Warfarin 5 mg',
    action: 'Continue',
    reasonItemId: null,
    reasonName: null,
    notes: null,
    prescriberClarificationId: null,
    clarificationQuestion: null,
    clarificationStatus: null,
    interventionId: null,
    decidedAt: null,
    isOpenDiscrepancy: false,
    ...overrides,
  };
}

function review(overrides: Partial<ReconciliationReview> = {}): ReconciliationReview {
  return {
    id: 'review-1',
    patientId: 'patient-1',
    patientName: 'Test Patient',
    mrn: 'MRN-1',
    encounterId: 'encounter-1',
    transitionType: 'Admission',
    status: 'InProgress',
    historySource: 'PatientsOwnMedicines',
    historyConfidence: 'High',
    historyObtainedAt: '2026-06-01T09:00:00Z',
    completedAt: null,
    notes: null,
    openDiscrepancyCount: 0,
    items: [item()],
    ...overrides,
  };
}

interface PageInternals {
  reviews(): ReconciliationReview[];
  pending: Record<string, string>;
  pendingReason: Record<string, string | null>;
  pendingQuestion: Record<string, string>;
  canSubmit(item: ReconciliationItem): boolean;
  decide(item: ReconciliationItem): void;
  setSource(review: ReconciliationReview, source: string): void;
}

describe('reconciliation rules (HIS-095)', () => {
  it('asks for a reason only where the decision changes something', () => {
    expect(needsAReason('Stop')).toBe(true);
    expect(needsAReason('Change')).toBe(true);
    expect(needsAReason('Substitute')).toBe(true);
    expect(needsAReason('Hold')).toBe(true);

    expect(needsAReason('Continue')).toBe(false);
    expect(needsAReason('New')).toBe(false);
    expect(needsAReason('NeedsClarification')).toBe(false);
  });

  it('asks for the question only where the prescriber has to answer', () => {
    expect(needsThePrescriber('NeedsClarification')).toBe(true);
    expect(needsThePrescriber('Continue')).toBe(false);
  });

  it('tones a medicine waiting on the prescriber as the one to read first', () => {
    expect(actionTone('NeedsClarification')).toBe('danger');
    expect(actionTone('Stop')).toBe('warn');
    expect(actionTone('Continue')).toBe('success');
    expect(actionTone('New')).toBe('secondary');
  });

  it('never calls a history nobody could obtain high confidence', () => {
    expect(confidenceFor('NotObtained', 'High')).toBe('Low');
    expect(confidenceFor('PatientsOwnMedicines', 'High')).toBe('High');
  });
});

describe('ReconciliationPage (HIS-095)', () => {
  let decide: jest.Mock;
  let recordHistory: jest.Mock;

  function configure(rows: ReconciliationReview[]) {
    decide = jest.fn().mockReturnValue(of({ id: 'item-1' }));
    recordHistory = jest.fn().mockReturnValue(of({ id: 'review-1' }));

    TestBed.configureTestingModule({
      imports: [ReconciliationPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ReconciliationService,
          useValue: {
            worklist: () => of(rows),
            decide,
            recordHistory,
            complete: jest.fn().mockReturnValue(of({ id: 'review-1' })),
          },
        },
        { provide: PharmacyReferenceService, useValue: { lookup: () => of([]) } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { success: jest.fn(), error: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(ReconciliationPage, { set: { template: '', imports: [] } });
  }

  async function page(rows: ReconciliationReview[]): Promise<PageInternals> {
    configure(rows);
    await TestBed.compileComponents();
    return TestBed.createComponent(ReconciliationPage).componentInstance as unknown as PageInternals;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('will not send a decision that stops a medicine with no reason', async () => {
    const component = await page([review()]);
    const row = item();

    component.pending[row.id] = 'Stop';

    // The form asks for what the rule requires rather than letting the server refuse.
    expect(component.canSubmit(row)).toBe(false);

    component.pendingReason[row.id] = 'reason-1';
    expect(component.canSubmit(row)).toBe(true);

    component.decide(row);
    expect(decide).toHaveBeenCalledWith(row.id, 'Stop', 'reason-1', null, null);
  });

  it('will not ask the prescriber nothing', async () => {
    const component = await page([review()]);
    const row = item();

    component.pending[row.id] = 'NeedsClarification';
    expect(component.canSubmit(row)).toBe(false);

    component.pendingQuestion[row.id] = '  ';
    expect(component.canSubmit(row)).toBe(false);

    component.pendingQuestion[row.id] = 'Is the home dose 5 mg?';
    expect(component.canSubmit(row)).toBe(true);

    component.decide(row);
    expect(decide).toHaveBeenCalledWith(row.id, 'NeedsClarification', null, null, 'Is the home dose 5 mg?');
  });

  it('forces low confidence when no history could be obtained', async () => {
    const component = await page([review({ historyConfidence: 'High' })]);

    component.setSource(component.reviews()[0], 'NotObtained');

    expect(recordHistory).toHaveBeenCalledWith('review-1', 'NotObtained', 'Low');
  });
});
