import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { renderGs1DataMatrixSvg } from './dispense-label-code';
import { DispenseLabelsPage } from './dispense-labels.page';
import { Dispense, DispenseLabel, DispenseLabelSheet } from './queue.models';
import { QueueService } from './queue.service';
import { LabelTemplateService } from '../label-templates/label-templates.service';

function label(ordinal: number, lineId: string): DispenseLabel {
  return {
    dispenseId: 'disp-1',
    dispenseNumber: 'DISP-2026-000123',
    dispenseLineId: lineId,
    lineOrdinal: ordinal,
    labelSerial: `DISP-2026-000123/${String(ordinal).padStart(2, '0')}`,
    patientId: 'patient',
    patientName: 'Test Patient',
    patientMrn: 'MRN-1',
    medicationGenericName: 'Amoxicillin',
    medicationGenericNameAr: null,
    strengthDisplay: '500 mg',
    doseFormName: 'Tablet',
    doseFormNameAr: null,
    brandName: 'Amoxil',
    brandNameAr: null,
    doseInstruction: '500 mg',
    frequencyInstruction: 'TDS',
    routeDisplay: 'Oral',
    instructions: 'After food',
    quantity: 21,
    lotNumber: 'LOT-A1',
    expiryDate: '2027-03-31',
    beyondUseDate: null,
    isHighAlert: true,
    isLookAlikeSoundAlike: false,
    isControlled: false,
    requiresRefrigeration: false,
    isSubstitution: false,
    pharmacyLocationName: 'OPD',
    dispensedAt: '2026-06-01T09:00:00Z',
    gtin: '04006381333931',
    gs1ElementString: `(01)04006381333931(17)270331(10)LOT-A1(21)DISP-2026-000123/${String(ordinal).padStart(2, '0')}`,
    gs1Payload: '',
  };
}

function sheet(templateId = 'small'): DispenseLabelSheet {
  const templates = [
    { id: 'small', code: 'PH-DISP-62X29', name: '62 × 29', arabicName: null, widthMm: 62, heightMm: 29, symbology: 'Gs1DataMatrix' as const, isDefault: true },
    { id: 'large', code: 'PH-DISP-100X50', name: '100 × 50', arabicName: null, widthMm: 100, heightMm: 50, symbology: 'Gs1DataMatrix' as const, isDefault: false },
  ];
  const template = templates.find((t) => t.id === templateId) ?? templates[0];
  return { template, templates, labels: [label(1, 'line-1'), label(2, 'line-2')] };
}

function dispense(id: string, status: Dispense['status'], finalizedAt: string): Dispense {
  return {
    id,
    number: `DISP-${id}`,
    pharmacyOrderId: 'order-1',
    patientId: 'patient',
    patientName: 'Test Patient',
    patientMrn: 'MRN-1',
    pharmacyLocationId: 'loc',
    pharmacyLocationName: 'OPD',
    status,
    dispensedByUserId: 'u',
    dispensedByName: 'Pat',
    checkedByUserId: null,
    checkedByName: null,
    finalizedAt,
    notes: null,
    stockCommitError: null,
    reversalOfDispenseId: null,
    lines: [],
  } as Dispense;
}

type PageInternals = {
  sheet: () => DispenseLabelSheet | null;
  printable: () => DispenseLabel[];
  dispenseId: () => string | null;
  templateId: () => string | null;
  errorMessage: () => string | null;
  toggle: (lineId: string, selected: boolean) => void;
  selectTemplate: (id: string) => void;
  codeFor: (label: DispenseLabel) => unknown;
};

describe('DispenseLabelsPage (HIS-053)', () => {
  const dispenseLabels = jest.fn();
  const dispenses = jest.fn();
  const prints = jest.fn();
  const recordPrint = jest.fn();

  function configure(params: Record<string, string>): void {
    dispenseLabels.mockReset();
    dispenses.mockReset();
    prints.mockReset().mockReturnValue(of([]));
    recordPrint.mockReset().mockReturnValue(of({ id: 'print-1' }));
    dispenseLabels.mockImplementation((_id: string, _lines: string[], templateId: string | null) => of(sheet(templateId ?? 'small')));

    TestBed.configureTestingModule({
      imports: [DispenseLabelsPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: of(convertToParamMap(params)),
            snapshot: { paramMap: convertToParamMap(params), queryParamMap: convertToParamMap({}) },
          },
        },
        { provide: QueueService, useValue: { dispenseLabels, dispenses } },
        { provide: LabelTemplateService, useValue: { prints, recordPrint } },
        { provide: ToastService, useValue: { error: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(DispenseLabelsPage, { set: { template: '', imports: [] } });
  }

  it('loads the sheet for a dispense and prints every line by default', async () => {
    configure({ id: 'disp-1' });
    await TestBed.compileComponents();

    const page = TestBed.createComponent(DispenseLabelsPage).componentInstance as unknown as PageInternals;

    expect(dispenseLabels).toHaveBeenCalledWith('disp-1', [], null);
    expect(page.sheet()?.template.id).toBe('small');
    expect(page.printable().map((l) => l.lineOrdinal)).toEqual([1, 2]);

    page.toggle('line-1', false);
    expect(page.printable().map((l) => l.lineOrdinal)).toEqual([2]);

    page.toggle('line-1', true);
    expect(page.printable()).toHaveLength(2);
  });

  it('reloads with the chosen template', async () => {
    configure({ id: 'disp-1' });
    await TestBed.compileComponents();
    const page = TestBed.createComponent(DispenseLabelsPage).componentInstance as unknown as PageInternals;

    page.selectTemplate('large');

    expect(dispenseLabels).toHaveBeenLastCalledWith('disp-1', [], 'large');
    expect(page.sheet()?.template.widthMm).toBe(100);
    expect(page.templateId()).toBe('large');
  });

  it('from a queue row, takes the latest live dispense of the order', async () => {
    configure({ orderId: 'order-1' });
    dispenses.mockReturnValue(
      of([
        dispense('old', 'Finalized', '2026-06-01T08:00:00Z'),
        dispense('reversed', 'Reversed', '2026-06-01T10:00:00Z'),
        dispense('new', 'Finalized', '2026-06-01T09:00:00Z'),
      ]),
    );
    await TestBed.compileComponents();

    const page = TestBed.createComponent(DispenseLabelsPage).componentInstance as unknown as PageInternals;

    expect(dispenses).toHaveBeenCalledWith({ pharmacyOrderId: 'order-1' });
    expect(page.dispenseId()).toBe('new');
    expect(dispenseLabels).toHaveBeenCalledWith('new', [], null);
  });

  it('says so when no dispense template is configured', async () => {
    configure({ id: 'disp-1' });
    dispenseLabels.mockReturnValue(throwError(() => ({ error: { title: 'LabelTemplate.NoDispenseTemplate' } })));
    await TestBed.compileComponents();

    const page = TestBed.createComponent(DispenseLabelsPage).componentInstance as unknown as PageInternals;

    expect(page.errorMessage()).toBe('labels.noTemplate');
    expect(page.sheet()).toBeNull();
  });

  it('draws a GS1 DataMatrix from the element string', () => {
    const svg = renderGs1DataMatrixSvg('(01)04006381333931(17)270331(10)LOT-A1(21)DISP-2026-000123/01');

    expect(svg).toContain('<svg');
    expect(renderGs1DataMatrixSvg('', 'Gs1DataMatrix')).toBe('');
  });

  it('records every label before printing, and prints nothing it could not record (spec §26)', async () => {
    configure({ id: 'disp-1' });
    await TestBed.compileComponents();
    const page = TestBed.createComponent(DispenseLabelsPage).componentInstance as unknown as { print(): void };
    const browserPrint = jest.spyOn(window, 'print').mockImplementation(() => undefined);

    page.print();
    expect(recordPrint).toHaveBeenCalledTimes(2);
    expect(recordPrint).toHaveBeenCalledWith(expect.objectContaining({ dispenseId: 'disp-1', dispenseLineId: 'line-1', isReprint: false }));
    expect(browserPrint).toHaveBeenCalledTimes(1);

    browserPrint.mockClear();
    recordPrint.mockReturnValue(throwError(() => ({ message: 'refused' })));
    page.print();
    expect(browserPrint).not.toHaveBeenCalled();
    browserPrint.mockRestore();
  });

  it('asks why before a reprint, and sends the reason with the lines printed before', async () => {
    configure({ id: 'disp-1' });
    prints.mockReturnValue(of([{ id: 'p0', dispenseLineId: 'line-1' }]));
    await TestBed.compileComponents();
    const page = TestBed.createComponent(DispenseLabelsPage).componentInstance as unknown as {
      print(): void;
      reprintOpen(): boolean;
      reprintNeedsReason(): boolean;
      reprintReason: { set(v: unknown): void };
      recordAndPrint(): void;
    };
    const browserPrint = jest.spyOn(window, 'print').mockImplementation(() => undefined);

    page.print();
    expect(page.reprintOpen()).toBe(true);
    expect(recordPrint).not.toHaveBeenCalled();
    expect(page.reprintNeedsReason()).toBe(true); // the fixture's label is high-alert

    page.reprintReason.set({ id: 'jam', code: 'JAM', nameEn: 'Printer jam', nameAr: null });
    page.recordAndPrint();

    expect(recordPrint).toHaveBeenCalledWith(expect.objectContaining({ dispenseLineId: 'line-1', isReprint: true, reprintReasonItemId: 'jam' }));
    expect(recordPrint).toHaveBeenCalledWith(expect.objectContaining({ dispenseLineId: 'line-2', isReprint: false, reprintReasonItemId: null }));
    expect(browserPrint).toHaveBeenCalled();
    browserPrint.mockRestore();
  });
});
