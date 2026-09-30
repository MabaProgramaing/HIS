import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { ScanFeedbackService, ToastService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { ControlledDrugService } from '../controlled/controlled.service';
import { QueueService } from '../queue/queue.service';
import { ControlledCountPage } from './controlled-count.page';
import { DispensePickPage } from './dispense-pick.page';
import { HandheldHubPage } from './handheld-hub.page';
import { ManifestScan, PharmacyScanResolution, RegisterLocationScan } from './handheld.models';
import { HandheldService } from './handheld.service';
import { PharmacyScannerModeService } from './scanner-mode.service';
import { WardDeliveryPage } from './ward-delivery.page';

const LINE = (dispenseId: string, dispenseLineId: string, warnings: string[] = []): PharmacyScanResolution => ({
  kind: 'dispense-line',
  dispenseLine: {
    dispenseId, dispenseNumber: dispenseId === 'd1' ? 'DISP-1' : 'DISP-2', dispenseLineId, lineOrdinal: 1, patientId: 'p1', patientName: 'Pat Ient', patientMrn: 'MRN1',
    medicationGenericName: 'Morphine', brandName: 'Morphine sulfate', quantity: 2, lotNumber: 'LOT-CD', expiryDate: null, status: 'Finalized', warnings,
  },
  manifest: null,
  registerLocation: null,
});

const MANIFEST: ManifestScan = {
  manifestKey: 'CF-ABCDEF12-202606010800', wardId: 'w1', wardName: 'Ward 3', pharmacyLocationId: 'loc', pharmacyLocationName: 'Main', windowStart: '2026-06-01T08:00:00Z', deliveredCount: 1,
  lines: [
    { dispenseId: 'd1', dispenseNumber: 'DISP-1', patientId: 'p1', patientName: 'Pat One', patientMrn: null, bedCode: 'B1', medicationDisplay: 'Morphine 10 mg', productName: 'Morphine sulfate', quantity: 2, lotNumber: null, delivered: true },
    { dispenseId: 'd2', dispenseNumber: 'DISP-2', patientId: 'p2', patientName: 'Pat Two', patientMrn: null, bedCode: 'B2', medicationDisplay: 'Morphine 10 mg', productName: 'Morphine sulfate', quantity: 2, lotNumber: null, delivered: false },
  ],
};

const LOCATION: RegisterLocationScan = {
  pharmacyLocationId: 'loc', code: 'CD', name: 'Controlled Cupboard', allowsControlledDrugs: true,
  products: [
    { medicationProductId: 'prod', productBrandName: 'Morphine sulfate', medicationConceptId: 'c', medicationName: 'Morphine 10 mg', stockLotId: 'lot', lotNumber: 'LOT-CD', expectedBalance: 88, lastCountedAt: '2026-05-31T23:00:00Z' },
  ],
};

/**
 * The pharmacy handheld (HIS-067), each page with its template stubbed out: the hub goes where the
 * scan points; picking confirms a line of this dispense and refuses another's or a mismatched lot;
 * ward delivery opens a manifest, ticks its dispenses by label and marks the ticked ones delivered
 * to the named nurse; a controlled count opens a register location by code and records the count
 * with its witness for the period since the last one. Nothing here needs a pointer.
 */
describe('pharmacy handheld', () => {
  const handheld = { resolve: jest.fn() };
  const queue = { dispense: jest.fn(), searchStaff: jest.fn(() => of([])), markDelivered: jest.fn() };
  const controlled = { recordReconciliation: jest.fn() };
  const toast = { success: jest.fn(), error: jest.fn() };
  const feedback = { accepted: jest.fn(), rejected: jest.fn() };
  let navigate: jest.SpyInstance;

  function create<T>(page: Type<T>, params: Record<string, string> = {}, query: Record<string, string> = {}): T {
    TestBed.configureTestingModule({
      imports: [page],
      providers: [
        provideRouter([]),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap(params), queryParamMap: convertToParamMap(query) } } },
        { provide: HandheldService, useValue: handheld },
        { provide: QueueService, useValue: queue },
        { provide: ControlledDrugService, useValue: controlled },
        { provide: ToastService, useValue: toast },
        { provide: ScanFeedbackService, useValue: feedback },
      ],
    });
    TestBed.overrideComponent(page, { set: { template: '', imports: [] } });
    navigate = jest.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(page);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    sessionStorage.clear();
    queue.dispense.mockReturnValue(of({
      id: 'd1', number: 'DISP-1', patientName: 'Pat Ient', patientMrn: 'MRN1',
      lines: [
        { id: 'l1', medicationName: 'Morphine 10 mg', productBrandName: 'Morphine sulfate', quantity: 2, lotNumber: 'LOT-CD' },
        { id: 'l2', medicationName: 'Paracetamol 500 mg', productBrandName: 'Panadol', quantity: 10, lotNumber: null },
      ],
    }));
    queue.markDelivered.mockReturnValue(of(undefined));
    controlled.recordReconciliation.mockReturnValue(of({ id: 'rec-1' }));
  });

  it('hub: goes where the scan points, and beeps at a code the server does not know', () => {
    type Hub = { onScan: (c: string) => void; echo: () => { outcome: string } | null };
    const hub = create(HandheldHubPage) as unknown as Hub;

    handheld.resolve.mockReturnValueOnce(of(LINE('d1', 'l1')));
    hub.onScan('DISP-1/01');
    expect(navigate).toHaveBeenCalledWith(['/handheld/pick', 'd1'], { queryParams: { line: 'l1' } });

    handheld.resolve.mockReturnValueOnce(of({ kind: 'manifest', manifest: MANIFEST, dispenseLine: null, registerLocation: null }));
    hub.onScan(MANIFEST.manifestKey);
    expect(navigate).toHaveBeenCalledWith(['/handheld/delivery'], { queryParams: { manifest: MANIFEST.manifestKey } });

    handheld.resolve.mockReturnValueOnce(of({ kind: 'register-location', registerLocation: LOCATION, dispenseLine: null, manifest: null }));
    hub.onScan('CD');
    expect(navigate).toHaveBeenCalledWith(['/handheld/count'], { queryParams: { location: 'CD' } });

    handheld.resolve.mockReturnValueOnce(throwError(() => new Error('404')));
    hub.onScan('???');
    expect(feedback.rejected).toHaveBeenCalledTimes(1);
    expect(hub.echo()?.outcome).toBe('rejected');
  });

  it('pick: confirms a line of this dispense by label, refuses another dispense or a mismatched lot, and can be tapped', () => {
    type Pick = { onScan: (c: string) => void; toggle: (id: string) => void; confirmed: () => ReadonlySet<string>; allConfirmed: () => boolean; nextExpected: () => string | null; echo: () => { outcome: string; message: string } | null };
    const page = create(DispensePickPage, { dispenseId: 'd1' }, { line: 'l1' }) as unknown as Pick;

    expect(queue.dispense).toHaveBeenCalledWith('d1');
    expect([...page.confirmed()]).toEqual(['l1']);
    expect(page.nextExpected()).toBe('Paracetamol 500 mg · Panadol');

    handheld.resolve.mockReturnValueOnce(of(LINE('d2', 'x1')));
    page.onScan('DISP-2/01');
    expect(page.echo()?.outcome).toBe('rejected');
    expect(feedback.rejected).toHaveBeenCalledTimes(1);

    handheld.resolve.mockReturnValueOnce(of(LINE('d1', 'l2', ['The scanned lot (LOT-X) does not match the dispensed lot (none).'])));
    page.onScan('DISP-1/02');
    expect(page.echo()?.message).toContain('LOT-X');
    expect([...page.confirmed()]).toEqual(['l1']);

    handheld.resolve.mockReturnValueOnce(of(LINE('d1', 'l2')));
    page.onScan('DISP-1/02');
    expect(feedback.accepted).toHaveBeenCalledTimes(1);
    expect(page.allConfirmed()).toBe(true);
    expect(page.nextExpected()).toBeNull();

    page.toggle('l2');
    expect(page.allConfirmed()).toBe(false);
  });

  it('delivery: opens the manifest from the URL, ticks a dispense by label, and marks the ticked ones delivered to the nurse', () => {
    type Delivery = { onScan: (c: string) => void; onReceiverChange: (v: unknown) => void; confirmDelivery: () => void; pending: () => { dispenseId: string }[]; manifest: () => ManifestScan | null; echo: () => { outcome: string; message: string } | null };
    handheld.resolve.mockReturnValueOnce(of({ kind: 'manifest', manifest: MANIFEST, dispenseLine: null, registerLocation: null }));
    const page = create(WardDeliveryPage, {}, { manifest: MANIFEST.manifestKey }) as unknown as Delivery;

    expect(handheld.resolve).toHaveBeenCalledWith(MANIFEST.manifestKey);
    expect(page.manifest()?.lines).toHaveLength(2);

    // A dispense not on the manifest is refused; one already delivered is acknowledged, not ticked.
    handheld.resolve.mockReturnValueOnce(of(LINE('d9', 'z')));
    page.onScan('DISP-9/01');
    expect(page.echo()?.outcome).toBe('rejected');
    handheld.resolve.mockReturnValueOnce(of(LINE('d1', 'l1')));
    page.onScan('DISP-1/01');
    expect(page.echo()?.outcome).toBe('accepted');
    expect(page.pending()).toEqual([]);

    handheld.resolve.mockReturnValueOnce(of(LINE('d2', 'l2')));
    page.onScan('DISP-2/01');
    expect(page.pending().map((l) => l.dispenseId)).toEqual(['d2']);

    page.confirmDelivery(); // no nurse named yet
    expect(queue.markDelivered).not.toHaveBeenCalled();

    page.onReceiverChange({ id: 'nurse-1', name: 'Nur Se', username: 'nurse' });
    page.confirmDelivery();
    expect(queue.markDelivered).toHaveBeenCalledTimes(1);
    expect(queue.markDelivered).toHaveBeenCalledWith('d2', 'nurse-1', 'handheld.delivery.note'); // the catalog is not loaded here; the key stands for the note
    expect(page.manifest()?.lines.every((l) => l.delivered)).toBe(true);
    expect(page.manifest()?.deliveredCount).toBe(2);
    expect(toast.success).toHaveBeenCalled();
  });

  it('count: opens the register location by code and records a count with its witness for the period since the last one', () => {
    type Count = { onScan: (c: string) => void; select: (p: unknown) => void; countedValue: { set: (v: number | null) => void }; onWitnessChange: (v: unknown) => void; canSave: () => boolean; save: () => void; variance: () => { value: number } | null; counted: () => ReadonlyMap<string, { variance: number }>; location: () => RegisterLocationScan | null };
    handheld.resolve.mockReturnValueOnce(of({ kind: 'register-location', registerLocation: LOCATION, dispenseLine: null, manifest: null }));
    const page = create(ControlledCountPage, {}, { location: 'CD' }) as unknown as Count;

    expect(page.location()?.name).toBe('Controlled Cupboard');
    expect(page.canSave()).toBe(false);

    page.select(LOCATION.products[0]);
    page.countedValue.set(86);
    expect(page.variance()).toEqual({ value: -2 });
    expect(page.canSave()).toBe(false);
    page.onWitnessChange({ id: 'wit-1', name: 'Wit Ness', username: 'witness' });
    expect(page.canSave()).toBe(true);

    page.save();

    expect(controlled.recordReconciliation).toHaveBeenCalledTimes(1);
    const [request] = controlled.recordReconciliation.mock.calls[0];
    expect(request).toEqual(expect.objectContaining({
      pharmacyLocationId: 'loc', medicationProductId: 'prod', stockLotId: 'lot', countedClosingBalance: 86, witnessUserId: 'wit-1', periodStart: '2026-05-31T23:00:00.000Z',
    }));
    expect(page.counted().get('prod|lot')?.variance).toBe(-2);
    expect(feedback.rejected).toHaveBeenCalledTimes(1);

    // A label scanned here is not a location.
    handheld.resolve.mockReturnValueOnce(of(LINE('d1', 'l1')));
    page.onScan('DISP-1/01');
    expect(feedback.rejected).toHaveBeenCalledTimes(2);
  });

  it('scanner mode: belongs to the device for the session, with the wedge terminator beside it', () => {
    TestBed.configureTestingModule({});
    const service = TestBed.inject(PharmacyScannerModeService);
    expect(service.enabled()).toBe(false);
    expect(service.terminator()).toBe('both');
    service.toggle();
    service.setTerminator('tab');
    expect(sessionStorage.getItem('his-pharmacy.scanner-mode')).toBe('1');
    expect(sessionStorage.getItem('his-pharmacy.scanner-terminator')).toBe('tab');
  });
});
