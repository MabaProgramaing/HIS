import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { LocationService } from '../locations/location.service';
import { CycleFillPage, CycleFillRow, fillableRows, toRows } from './cycle-fill.page';
import { CycleFillLine, CycleFillManifest, CycleFillProposal, ExecuteCycleFillRequest } from './queue.models';
import { QueueService } from './queue.service';

function line(orderId: string, overrides: Partial<CycleFillLine> = {}): CycleFillLine {
  return {
    pharmacyOrderId: orderId,
    patientId: 'patient',
    patientName: 'Test Patient',
    patientMrn: 'MRN-1',
    bedCode: 'B-01',
    medicationDisplay: 'Amoxicillin 500 mg',
    medicationConceptId: 'concept',
    medicationProductId: 'product',
    productName: 'Amoxil',
    stockLotId: 'lot',
    lotNumber: 'LOT-A',
    availableQuantity: 50,
    dosesDue: 3,
    firstDueAt: '2026-06-01T12:00:00Z',
    onWard: 1,
    proposedQuantity: 2,
    isExcluded: false,
    exclusionReason: null,
    ...overrides,
  };
}

const proposal: CycleFillProposal = {
  wardId: 'ward',
  wardName: 'Ward A',
  pharmacyLocationId: 'loc',
  windowStart: '2026-06-01T08:00:00Z',
  windowEnd: '2026-06-02T08:00:00Z',
  manifestKey: 'CF-WARD-202606010800',
  lines: [
    line('o1'),
    line('o2', { medicationDisplay: 'Morphine 10 mg', isExcluded: true, exclusionReason: 'Controlled medication', proposedQuantity: 0 }),
    line('o3', { proposedQuantity: 0, onWard: 4 }),
  ],
};

const manifest: CycleFillManifest = {
  manifestKey: proposal.manifestKey,
  wardId: 'ward',
  wardName: 'Ward A',
  pharmacyLocationId: 'loc',
  windowStart: proposal.windowStart,
  windowEnd: proposal.windowEnd,
  filledAt: '2026-06-01T08:05:00Z',
  filledByUserId: 'pharmacist',
  delivered: true,
  replayed: false,
  lines: [
    {
      dispenseId: 'd1',
      dispenseNumber: 'DISP-2026-000001',
      pharmacyOrderId: 'o1',
      patientId: 'patient',
      patientName: 'Test Patient',
      patientMrn: 'MRN-1',
      bedCode: 'B-01',
      medicationDisplay: 'Amoxicillin 500 mg',
      productName: 'Amoxil',
      quantity: 2,
      lotNumber: 'LOT-A',
    },
  ],
};

type PageInternals = {
  wardId: { set: (v: string) => void };
  locationId: { set: (v: string) => void; (): string | null };
  windowHours: { set: (v: number) => void };
  rows: () => CycleFillRow[];
  fillable: () => CycleFillRow[];
  excludedCount: () => number;
  manifest: () => CycleFillManifest | null;
  errorMessage: () => string | null;
  propose: () => void;
  fill: () => void;
  onSelectionChange: (selection: CycleFillRow[]) => void;
  setQuantity: (row: CycleFillRow, quantity: number | null) => void;
};

describe('CycleFillPage (HIS-054)', () => {
  const cycleFillProposal = jest.fn();
  const executeCycleFill = jest.fn();

  function configure(): void {
    cycleFillProposal.mockReset().mockReturnValue(of(proposal));
    executeCycleFill.mockReset().mockReturnValue(of(manifest));

    TestBed.configureTestingModule({
      imports: [CycleFillPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: QueueService,
          useValue: {
            wards: () => of([{ id: 'ward', code: 'WA', nameEn: 'Ward A', nameAr: null, isActive: true }]),
            cycleFillProposal,
            executeCycleFill,
            searchStaff: () => of([]),
          },
        },
        { provide: LocationService, useValue: { list: () => of([{ id: 'loc', code: 'IPD', nameEn: 'Inpatient', nameAr: null, serviceType: 'Inpatient', warehouseId: 'wh' }]) } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(CycleFillPage, { set: { template: '', imports: [] } });
  }

  it('turns the proposal into rows: fillable lines ticked at the proposed quantity, excluded ones not', () => {
    const rows = toRows(proposal);

    expect(rows.map((r) => r.selected)).toEqual([true, false, false]);
    expect(rows.map((r) => r.quantity)).toEqual([2, 0, 0]);
    expect(fillableRows(rows).map((r) => r.pharmacyOrderId)).toEqual(['o1']);
  });

  it('proposes for the chosen ward and window, and the only pharmacy is pre-selected', async () => {
    configure();
    await TestBed.compileComponents();
    const page = TestBed.createComponent(CycleFillPage).componentInstance as unknown as PageInternals;

    expect(page.locationId()).toBe('loc');

    page.wardId.set('ward');
    page.windowHours.set(12);
    page.propose();

    expect(cycleFillProposal).toHaveBeenCalledWith('ward', 'loc', 12);
    expect(page.rows()).toHaveLength(3);
    expect(page.excludedCount()).toBe(1);
    expect(page.fillable().map((r) => r.pharmacyOrderId)).toEqual(['o1']);
  });

  it('sends only the ticked lines with the edited quantities and the proposal window, then shows the manifest', async () => {
    configure();
    await TestBed.compileComponents();
    const page = TestBed.createComponent(CycleFillPage).componentInstance as unknown as PageInternals;

    page.wardId.set('ward');
    page.propose();

    const [amox, , para] = page.rows();
    page.setQuantity(amox, 3);
    page.onSelectionChange([...page.rows().filter((r) => r.selected), para]);
    page.setQuantity(para, 1);

    expect(page.fillable().map((r) => r.pharmacyOrderId)).toEqual(['o1', 'o3']);

    page.fill();

    const request = executeCycleFill.mock.calls[0][0] as ExecuteCycleFillRequest;
    expect(request.windowStart).toBe(proposal.windowStart);
    expect(request.lines).toEqual([
      { pharmacyOrderId: 'o1', medicationProductId: 'product', quantity: 3, stockLotId: 'lot' },
      { pharmacyOrderId: 'o3', medicationProductId: 'product', quantity: 1, stockLotId: 'lot' },
    ]);
    expect(page.manifest()?.manifestKey).toBe(proposal.manifestKey);
  });

  it('shows the server refusal and keeps the proposal', async () => {
    configure();
    executeCycleFill.mockReturnValue(throwError(() => ({ error: { detail: 'controlled line refused' } })));
    await TestBed.compileComponents();
    const page = TestBed.createComponent(CycleFillPage).componentInstance as unknown as PageInternals;

    page.wardId.set('ward');
    page.propose();
    page.fill();

    expect(page.errorMessage()).toBe('controlled line refused');
    expect(page.manifest()).toBeNull();
    expect(page.rows()).toHaveLength(3);
  });
});
