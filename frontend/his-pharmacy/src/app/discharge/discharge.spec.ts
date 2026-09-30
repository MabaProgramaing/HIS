import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { DischargeLine, DischargePlan, hoursWaiting, progressLabel, statusTone } from './discharge.models';
import { DischargePage } from './discharge.page';
import { DischargeService } from './discharge.service';

function line(overrides: Partial<DischargeLine> = {}): DischargeLine {
  return {
    id: 'line-1',
    medicationOrderId: null,
    pharmacyOrderId: null,
    medicationDisplay: 'Apixaban 5 mg',
    quantityToSupply: 56,
    daysSupply: 28,
    isSupplied: false,
    suppliedAt: null,
    dispenseId: null,
    counselingRecordId: null,
    labelPrintedAt: null,
    notes: null,
    ...overrides,
  };
}

function plan(overrides: Partial<DischargePlan> = {}): DischargePlan {
  return {
    id: 'plan-1',
    patientId: 'patient-1',
    patientName: 'Test Patient',
    mrn: 'MRN-1',
    encounterId: 'encounter-1',
    wardId: 'ward-1',
    wardName: 'Ward B',
    dischargeSummaryId: 'summary-1',
    status: 'PartiallyReady',
    startedAt: '2026-06-01T08:00:00Z',
    readyAt: null,
    lineCount: 4,
    suppliedCount: 3,
    allowsDischarge: false,
    notes: null,
    lines: [line(), line({ id: 'line-2', isSupplied: true })],
    ...overrides,
  };
}

interface PageInternals {
  plans(): DischargePlan[];
  draftMedication: Record<string, string>;
  draftQuantity: Record<string, number | null>;
  draftDays: Record<string, number | null>;
  canAdd(plan: DischargePlan): boolean;
  addLine(plan: DischargePlan): void;
  supply(line: DischargeLine): void;
}

describe('discharge readiness (HIS-095)', () => {
  it('shows three of four as partially ready, which is not ready', () => {
    expect(statusTone('Ready')).toBe('success');
    expect(statusTone('PartiallyReady')).toBe('warn');
    expect(statusTone('InProgress')).toBe('secondary');

    // An empty plan is the dangerous one: pharmacy has not started, not "nothing needed".
    expect(statusTone('NotStarted')).toBe('danger');

    expect(progressLabel(plan())).toBe('3 / 4');
  });

  it('counts whole hours a discharge has waited on pharmacy', () => {
    expect(hoursWaiting('2026-06-01T08:00:00Z', new Date('2026-06-01T11:30:00Z'))).toBe(3);
    expect(hoursWaiting('2026-06-01T08:00:00Z', new Date('2026-06-01T07:00:00Z'))).toBe(0);
  });
});

describe('DischargePage (HIS-095)', () => {
  let addLine: jest.Mock;
  let supply: jest.Mock;
  let board: jest.Mock;

  function configure(rows: DischargePlan[]) {
    addLine = jest.fn().mockReturnValue(of({ id: 'line-3' }));
    supply = jest.fn().mockReturnValue(of('Ready'));
    board = jest.fn().mockReturnValue(of(rows));

    TestBed.configureTestingModule({
      imports: [DischargePage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: DischargeService,
          useValue: { board, addLine, supply, removeLine: jest.fn().mockReturnValue(of({ id: 'plan-1' })) },
        },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { success: jest.fn(), error: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(DischargePage, { set: { template: '', imports: [] } });
  }

  async function page(rows: DischargePlan[]): Promise<PageInternals> {
    configure(rows);
    await TestBed.compileComponents();
    return TestBed.createComponent(DischargePage).componentInstance as unknown as PageInternals;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('lists who is waiting on pharmacy', async () => {
    const component = await page([plan()]);

    expect(component.plans()).toHaveLength(1);
    expect(board).toHaveBeenCalledWith(null, true);
  });

  it('will not add a medicine with no quantity', async () => {
    const component = await page([plan()]);
    const target = plan();

    component.draftMedication[target.id] = 'Bisoprolol 2.5 mg';
    expect(component.canAdd(target)).toBe(false);

    component.draftQuantity[target.id] = 28;
    expect(component.canAdd(target)).toBe(true);

    component.addLine(target);

    expect(addLine).toHaveBeenCalledWith('plan-1', {
      medicationDisplay: 'Bisoprolol 2.5 mg',
      quantityToSupply: 28,
      daysSupply: null,
    });
  });

  it('records the label with the hand-over, because that is when it is printed', async () => {
    const component = await page([plan()]);

    component.supply(line());

    expect(supply).toHaveBeenCalledWith('line-1', { labelPrinted: true });
  });
});
