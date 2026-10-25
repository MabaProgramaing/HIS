import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { GREENLAND_APP_CONFIG, ToastService, type GreenLandAppConfig } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { ItemMovementAnalysis } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';
import { ItemMovementAnalysisComponent } from './item-movement-analysis.component';

const testConfig: GreenLandAppConfig = {
  apiBaseUrl: 'http://localhost:5080/api/v1',
  shellUrl: 'http://localhost:4200',
  moduleCode: 'test',
  production: false,
};

function analysisFor(itemId: string, monthsAnalyzed = 12): ItemMovementAnalysis {
  return {
    itemId,
    itemCode: 'ITEM-1',
    itemName: 'Acme gloves',
    itemArabicName: null,
    monthsAnalyzed,
    currentStockOnHand: 240,
    averageDailyIssueQuantity: 4,
    daysOfStockRemaining: 60,
    turnoverRate: 2.5,
    totalIssuedInPeriod: 1200,
    totalReceivedInPeriod: 1400,
    periodOverPeriodIssueTrendPercent: 12,
    peakIssueMonth: 3,
    peakIssueYear: 2026,
    peakIssueQuantity: 300,
    monthlyBreakdown: [
      { year: 2026, month: 1, receivedQuantity: 100, issuedQuantity: 80, adjustedQuantity: 0, endOfMonthBalance: 220 },
      { year: 2026, month: 2, receivedQuantity: 0, issuedQuantity: 40, adjustedQuantity: 0, endOfMonthBalance: 180 },
    ],
    warehouseBreakdown: [
      {
        warehouseId: 'wh-1',
        warehouseCode: 'MAIN',
        warehouseName: 'Main store',
        warehouseArabicName: null,
        quantityOnHand: 240,
        periodReceived: 100,
        periodIssued: 120,
      },
    ],
  };
}

/**
 * The figures themselves are the backend's; what is pinned here is that this component asks for the
 * right item over the right window, re-asks when either changes, and hands what it got back to its
 * host so a page above it need not fetch the same thing twice.
 */
describe('ItemMovementAnalysisComponent', () => {
  const ledgerService = { getItemMovementAnalysis: jest.fn() };
  const toast = { error: jest.fn(), success: jest.fn(), info: jest.fn() };

  function create(itemId = 'item-1') {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: LedgerService, useValue: ledgerService },
        { provide: ToastService, useValue: toast },
        { provide: GREENLAND_APP_CONFIG, useValue: testConfig },
      ],
    });

    const fixture = TestBed.createComponent(ItemMovementAnalysisComponent);
    fixture.componentRef.setInput('itemId', itemId);
    fixture.detectChanges();
    return fixture;
  }

  function internals(fixture: ReturnType<typeof create>) {
    return fixture.componentInstance as unknown as {
      analysis: () => ItemMovementAnalysis | null;
      loading: () => boolean;
      monthsBack: () => number;
      onPeriodChange: (months: number) => void;
      maxMonthlyQuantity: () => number;
      barHeight: (quantity: number) => number;
      monthLabel: (month: number) => string;
    };
  }

  beforeEach(() => {
    jest.clearAllMocks();
    ledgerService.getItemMovementAnalysis.mockImplementation((itemId: string, months: number) =>
      of(analysisFor(itemId, months)),
    );
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('reads the last twelve months for the item it was given', () => {
    create('item-7');

    expect(ledgerService.getItemMovementAnalysis).toHaveBeenCalledWith('item-7', 12);
  });

  it('re-reads over the window the user picked', () => {
    const fixture = create();

    internals(fixture).onPeriodChange(3);
    fixture.detectChanges();

    expect(ledgerService.getItemMovementAnalysis).toHaveBeenLastCalledWith('item-1', 3);
    expect(internals(fixture).analysis()?.monthsAnalyzed).toBe(3);
  });

  it('re-reads when it is pointed at a different item', () => {
    const fixture = create();

    fixture.componentRef.setInput('itemId', 'item-2');
    fixture.detectChanges();

    expect(ledgerService.getItemMovementAnalysis).toHaveBeenLastCalledWith('item-2', 12);
  });

  it('hands the figures to its host, so a page above it does not fetch them again', () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: LedgerService, useValue: ledgerService },
        { provide: ToastService, useValue: toast },
        { provide: GREENLAND_APP_CONFIG, useValue: testConfig },
      ],
    });

    const fixture = TestBed.createComponent(ItemMovementAnalysisComponent);
    const seen: ItemMovementAnalysis[] = [];
    fixture.componentRef.instance.loaded.subscribe((analysis) => seen.push(analysis));
    fixture.componentRef.setInput('itemId', 'item-1');
    fixture.detectChanges();

    expect(seen.map((a) => a.itemCode)).toEqual(['ITEM-1']);
    expect(ledgerService.getItemMovementAnalysis).toHaveBeenCalledTimes(1);
  });

  it('scales the bars against the tallest month, not against the first', () => {
    // The chart is drawn with percentage heights, so the divisor decides whether a quiet month is
    // visible at all. It is the largest received-or-issued figure in the window.
    const fixture = create();
    const page = internals(fixture);

    expect(page.maxMonthlyQuantity()).toBe(100);
    expect(page.barHeight(80)).toBe(80);
  });

  it('never divides by zero when nothing moved', () => {
    ledgerService.getItemMovementAnalysis.mockReturnValue(of({ ...analysisFor('item-1'), monthlyBreakdown: [] }));
    const fixture = create();

    expect(internals(fixture).maxMonthlyQuantity()).toBe(1);
    expect(internals(fixture).barHeight(0)).toBe(0);
  });

  it('stops showing a spinner when the read fails', () => {
    ledgerService.getItemMovementAnalysis.mockReturnValue(throwError(() => new Error('nope')));
    const fixture = create();

    expect(internals(fixture).loading()).toBe(false);
    expect(internals(fixture).analysis()).toBeNull();
    expect(toast.error).toHaveBeenCalled();
  });

  it('labels a month by name rather than by its number', () => {
    const page = internals(create());

    expect(page.monthLabel(1)).toBe('Jan');
    expect(page.monthLabel(12)).toBe('Dec');
    expect(page.monthLabel(13)).toBe('13');
  });
});
