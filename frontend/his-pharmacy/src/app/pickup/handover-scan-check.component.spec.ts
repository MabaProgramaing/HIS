import { TestBed } from '@angular/core/testing';
import { ScanFeedbackService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { LabelMismatch } from '../label-templates/label-templates.models';
import { LabelTemplateService } from '../label-templates/label-templates.service';
import { HandoverScanCheckComponent } from './handover-scan-check.component';
import { MedicationInstructionLine, MedicationInstructionSheet } from './pickup.models';
import { PickupService } from './pickup.service';

function line(id: string, name: string): MedicationInstructionLine {
  return {
    dispenseLineId: id,
    medicationName: name,
    brandName: null,
    strengthDisplay: null,
    doseFormName: null,
    quantity: 1,
    doseInstruction: null,
    scheduleInstruction: null,
    routeInstruction: null,
    techniqueNote: null,
    precautions: [],
    storageInstruction: null,
    expiryDate: null,
    lotNumber: null,
  };
}

const SHEET = {
  dispenseId: 'disp-1',
  dispenseNumber: 'D-0001',
  patientId: 'pat-1',
  patientName: 'Ali',
  patientMrn: null,
  language: 'English',
  isRightToLeft: false,
  pharmacyLocationName: 'Main',
  dispensedAt: null,
  lines: [line('line-1', 'Paracetamol 500mg'), line('line-2', 'Morphine 10mg')],
  generalAdvice: [],
} as unknown as MedicationInstructionSheet;

function verdict(overrides: Partial<LabelMismatch>): LabelMismatch {
  return {
    matches: true,
    risk: 'Low',
    isHardStop: false,
    labelClass: 'OutpatientPrescription',
    expectedSerial: 'D-0001/01',
    scannedCode: 'D-0001/01',
    medicationGenericName: 'Paracetamol',
    patientName: 'Ali',
    warnings: [],
    ...overrides,
  };
}

/**
 * The counter is the last point at which a wrong bag can be stopped, and
 * `GET /pharmacy/labels/scan-check` sat unused since HIS-081 while it went unchecked.
 *
 * The behaviour worth pinning is who decides. The server answers with `isHardStop` and says in its
 * own handler that the page must not decide for itself -- so a high-risk mismatch must be refused
 * with no override offered, a low-risk one must be overridable, and a failed request must be
 * neither, because inventing either answer is how a bag gets waved through on a network error.
 */
describe('HandoverScanCheckComponent', () => {
  const pickupService = { instructions: jest.fn() };
  const labelService = { checkScan: jest.fn() };
  const feedback = { accepted: jest.fn(), rejected: jest.fn() };

  function create(dispenseId = 'disp-1') {
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: PickupService, useValue: pickupService },
        { provide: LabelTemplateService, useValue: labelService },
        { provide: ScanFeedbackService, useValue: feedback },
      ],
    });

    const fixture = TestBed.createComponent(HandoverScanCheckComponent);
    fixture.componentRef.setInput('dispenseId', dispenseId);
    fixture.detectChanges();
    return fixture;
  }

  function internals(fixture: ReturnType<typeof create>) {
    return fixture.componentInstance as unknown as {
      lines: () => MedicationInstructionLine[];
      verified: () => ReadonlySet<string>;
      current: () => MedicationInstructionLine | null;
      mismatch: () => LabelMismatch | null;
      checkError: () => boolean;
      loadError: () => boolean;
      onScanned: (code: string) => void;
      acceptAnyway: () => void;
    };
  }

  beforeEach(() => {
    jest.clearAllMocks();
    pickupService.instructions.mockReturnValue(of(SHEET));
    labelService.checkScan.mockReturnValue(of(verdict({})));
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('asks for the first unverified bag, and checks the scan against that line', () => {
    const fixture = create();
    const page = internals(fixture);

    expect(page.current()?.dispenseLineId).toBe('line-1');

    page.onScanned('D-0001/01');

    expect(labelService.checkScan).toHaveBeenCalledWith('line-1', 'D-0001/01');
    expect(page.verified().has('line-1')).toBe(true);
    expect(page.current()?.dispenseLineId).toBe('line-2');
    expect(feedback.accepted).toHaveBeenCalled();
  });

  it('refuses a high-risk mismatch and offers no way past it', () => {
    labelService.checkScan.mockReturnValue(
      of(verdict({ matches: false, risk: 'High', isHardStop: true, warnings: ['Controlled drug.'] })),
    );
    const fixture = create();
    const page = internals(fixture);

    page.onScanned('D-0002/01');

    expect(page.verified().size).toBe(0);
    expect(page.mismatch()?.isHardStop).toBe(true);
    expect(feedback.rejected).toHaveBeenCalled();

    // Even called directly, the override does nothing: the component never recorded a line to
    // apply it to, so a stray click cannot clear a hard stop.
    page.acceptAnyway();
    expect(page.verified().size).toBe(0);
  });

  it('lets a pharmacist accept a low-risk mismatch, because the server said it may be overridden', () => {
    // The server's own reasoning: blocking every mismatched paracetamol label teaches people to
    // click through warnings.
    labelService.checkScan.mockReturnValue(of(verdict({ matches: false, risk: 'Low', isHardStop: false })));
    const fixture = create();
    const page = internals(fixture);

    page.onScanned('D-0001/02');
    expect(page.verified().size).toBe(0);

    page.acceptAnyway();

    expect(page.verified().has('line-1')).toBe(true);
    expect(page.mismatch()).toBeNull();
  });

  it('calls a failed check neither a match nor a mismatch', () => {
    labelService.checkScan.mockReturnValue(throwError(() => new Error('offline')));
    const fixture = create();
    const page = internals(fixture);

    page.onScanned('D-0001/01');

    expect(page.checkError()).toBe(true);
    expect(page.mismatch()).toBeNull();
    expect(page.verified().size).toBe(0);
    expect(feedback.rejected).toHaveBeenCalled();
  });

  it('clears a previous verdict when the next bag is scanned', () => {
    labelService.checkScan.mockReturnValueOnce(of(verdict({ matches: false, isHardStop: false })));
    const fixture = create();
    const page = internals(fixture);

    page.onScanned('wrong');
    expect(page.mismatch()).not.toBeNull();

    labelService.checkScan.mockReturnValue(of(verdict({})));
    page.onScanned('D-0001/01');

    expect(page.mismatch()).toBeNull();
    expect(page.verified().has('line-1')).toBe(true);
  });

  it('starts from nothing when the dialog is reopened on another patient', () => {
    // A verification carried over from the previous dispense is a bag nobody looked at.
    const fixture = create();
    const page = internals(fixture);

    page.onScanned('D-0001/01');
    expect(page.verified().size).toBe(1);

    fixture.componentRef.setInput('dispenseId', 'disp-2');
    fixture.detectChanges();

    expect(page.verified().size).toBe(0);
    expect(pickupService.instructions).toHaveBeenLastCalledWith('disp-2');
  });

  it('does not check anything once every bag is verified', () => {
    const fixture = create();
    const page = internals(fixture);

    page.onScanned('D-0001/01');
    page.onScanned('D-0001/02');
    expect(page.current()).toBeNull();

    labelService.checkScan.mockClear();
    page.onScanned('D-0001/03');

    expect(labelService.checkScan).not.toHaveBeenCalled();
  });

  it('says so rather than failing silently when the lines cannot be read', () => {
    pickupService.instructions.mockReturnValue(throwError(() => new Error('nope')));
    const fixture = create();

    expect(internals(fixture).loadError()).toBe(true);
    expect(internals(fixture).lines()).toEqual([]);
  });
});
