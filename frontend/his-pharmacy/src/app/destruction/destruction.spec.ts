import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { LocationService } from '../locations/location.service';
import { ProductService } from '../products/product.service';
import { QueueService } from '../queue/queue.service';
import { DestructionPage } from './destruction.page';
import { DestructionBatch, DestructionBatchStatus, destructionNextStep } from './destruction.models';
import { DestructionService } from './destruction.service';
import { WasteReportPage, isoDate } from './waste-report.page';

function batch(overrides: Partial<DestructionBatch> = {}): DestructionBatch {
  return {
    id: 'batch-1',
    number: 'DEST-2026-000001',
    pharmacyLocationId: 'loc-1',
    locationName: 'Central',
    status: 'Draft',
    method: 'Incineration',
    createdOn: '2026-06-01T08:00:00Z',
    createdByUserId: 'user-1',
    createdByName: 'Pat Pharm',
    authorisedAt: null,
    authorisedByUserId: null,
    authorisedByName: null,
    witnessUserId: null,
    witnessName: null,
    destroyedAt: null,
    destroyedByUserId: null,
    destroyedByName: null,
    certificateAttachmentId: null,
    certificateReference: null,
    totalQuantity: 0,
    lineCount: 0,
    notes: null,
    lines: [],
    ...overrides,
  };
}

describe('destructionNextStep (HIS-167)', () => {
  it('asks for lines before authorisation, because an empty batch cannot be authorised', () => {
    expect(destructionNextStep(batch({ lineCount: 0 }))).toBe('AddLines');
    expect(destructionNextStep(batch({ lineCount: 2 }))).toBe('Authorise');
  });

  it('asks for the destruction once the batch is authorised', () => {
    expect(destructionNextStep(batch({ status: 'Authorised', lineCount: 2 }))).toBe('Destroy');
  });

  it('STILL asks for the certificate after the stock has gone', () => {
    // The load-bearing case, and the reason this is derived rather than read off the status. A destroyed
    // batch looks finished -- the stock has left the ledger and nothing else will happen to it -- but it
    // still owes the document a regulator asks for, which is exactly the one forgotten once the shelf is
    // clear. "Destroyed" and "done" are not the same state.
    expect(destructionNextStep(batch({ status: 'Destroyed', lineCount: 2 }))).toBe('FileCertificate');

    expect(
      destructionNextStep(batch({ status: 'Destroyed', lineCount: 2, certificateAttachmentId: 'att-1' })),
    ).toBe('Complete');
  });

  it('asks nothing of a cancelled batch, whatever it contains', () => {
    expect(destructionNextStep(batch({ status: 'Cancelled', lineCount: 5 }))).toBe('None');
  });
});

describe('isoDate (HIS-167)', () => {
  it('keeps the date the pharmacist picked instead of shifting it to UTC', () => {
    // toISOString() would convert to UTC first, so a date chosen in a zone ahead of UTC becomes the
    // previous day -- and a waste report run on the 1st would silently omit the 1st.
    const midnightLocal = new Date(2026, 5, 1, 0, 30);

    expect(isoDate(midnightLocal)).toBe('2026-06-01');
    expect(isoDate(null)).toBeNull();
  });

  it('pads single-digit months and days', () => {
    expect(isoDate(new Date(2026, 0, 9, 12, 0))).toBe('2026-01-09');
  });
});

describe('DestructionPage (HIS-167)', () => {
  const rows = [
    batch({ id: 'a', status: 'Draft', lineCount: 0 }),
    batch({ id: 'b', status: 'Destroyed', lineCount: 3, totalQuantity: 12 }),
  ];

  const destructionService = {
    batches: jest.fn(() => of(rows.map((r) => ({ ...r })))),
    open: jest.fn(() => of('new-batch')),
    addLine: jest.fn(() => of('new-line')),
    authorise: jest.fn(() => of(undefined)),
    destroy: jest.fn(() => of(undefined)),
    attachCertificate: jest.fn(() => of(undefined)),
  };

  beforeEach(async () => {
    destructionService.batches.mockClear();
    destructionService.authorise.mockClear();
    destructionService.attachCertificate.mockClear();

    await TestBed.configureTestingModule({
      imports: [DestructionPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: DestructionService, useValue: destructionService },
        { provide: LocationService, useValue: { list: () => of([]) } },
        { provide: ProductService, useValue: { list: () => of([]) } },
        { provide: QueueService, useValue: { searchStaff: () => of([]) } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    })
      .overrideComponent(DestructionPage, { set: { template: '', imports: [] } })
      .compileComponents();
  });

  it('loads the register and tells each batch what it is waiting for', () => {
    const fixture = TestBed.createComponent(DestructionPage);
    const component = fixture.componentInstance as unknown as {
      batches: () => DestructionBatch[];
      nextStep: (batch: DestructionBatch) => string;
    };

    expect(component.batches().map((b) => component.nextStep(b))).toEqual(['AddLines', 'FileCertificate']);
  });

  it('authorises without a witness when none was named, rather than refusing locally', () => {
    // Whether a witness is required is policy, and policy lives on the server -- which also refuses an
    // authoriser who names themselves. A client-side "witness required" would be a second copy of a rule
    // it cannot see, and it would be wrong for every batch the policy exempts.
    const fixture = TestBed.createComponent(DestructionPage);
    const component = fixture.componentInstance as unknown as {
      select: (batch: DestructionBatch) => void;
      authorise: () => void;
    };

    component.select(batch({ id: 'a', lineCount: 2 }));
    component.authorise();

    expect(destructionService.authorise).toHaveBeenCalledWith('a', null);
  });

  it('files a certificate by identifier and trims what was pasted', () => {
    const fixture = TestBed.createComponent(DestructionPage);
    const component = fixture.componentInstance as unknown as {
      select: (batch: DestructionBatch) => void;
      certificateId: { set: (value: string) => void };
      attachCertificate: () => void;
    };

    component.select(batch({ id: 'b', status: 'Destroyed' }));
    component.certificateId.set('  att-9  ');
    component.attachCertificate();

    expect(destructionService.attachCertificate).toHaveBeenCalledWith('b', 'att-9');
  });

  it('keeps the open batch on the refreshed row after an action', () => {
    // Otherwise the dialog would go on showing the copy it was opened with, and an action would look as
    // though it had done nothing.
    const fixture = TestBed.createComponent(DestructionPage);
    const component = fixture.componentInstance as unknown as {
      select: (batch: DestructionBatch) => void;
      selected: () => DestructionBatch | null;
      load: () => void;
    };

    component.select(batch({ id: 'b', status: 'Draft', lineCount: 0 }));
    component.load();

    expect(component.selected()?.id).toBe('b');
    expect(component.selected()?.status).toBe<DestructionBatchStatus>('Destroyed');
  });

  it('filters the register server-side rather than in the page', () => {
    const fixture = TestBed.createComponent(DestructionPage);
    const component = fixture.componentInstance as unknown as {
      onStatusFilterChange: (status: DestructionBatchStatus | null) => void;
    };

    component.onStatusFilterChange('Authorised');

    expect(destructionService.batches).toHaveBeenLastCalledWith({ status: 'Authorised' });
  });
});

describe('WasteReportPage (HIS-167)', () => {
  const report = {
    fromDate: '2026-06-01',
    toDate: '2026-06-30',
    totalQuantityDestroyed: 42,
    batchesDestroyed: 3,
    controlledDestructions: 2,
    controlledQuantityDestroyed: 5,
    byReason: [
      { reason: 'Expired' as const, batchCount: 2, lineCount: 4, quantity: 30, productCount: 3 },
      { reason: 'Damaged' as const, batchCount: 1, lineCount: 1, quantity: 12, productCount: 1 },
    ],
  };

  const destructionService = { wasteReport: jest.fn(() => of(report)) };

  beforeEach(async () => {
    destructionService.wasteReport.mockClear();

    await TestBed.configureTestingModule({
      imports: [WasteReportPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: DestructionService, useValue: destructionService },
        { provide: LocationService, useValue: { list: () => of([]) } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    })
      .overrideComponent(WasteReportPage, { set: { template: '', imports: [] } })
      .compileComponents();
  });

  it('reports the waste totals and the controlled figures separately', () => {
    const fixture = TestBed.createComponent(WasteReportPage);
    const component = fixture.componentInstance as unknown as { report: () => typeof report | null };

    const loaded = component.report();

    // The assertion that matters: the waste total is NOT the sum of the two. They are destroyed under
    // different rules and reported to different people, so adding them would produce a figure useless to
    // both -- and the page shows them side by side for that reason.
    expect(loaded?.totalQuantityDestroyed).toBe(42);
    expect(loaded?.controlledQuantityDestroyed).toBe(5);
    expect(loaded?.byReason.reduce((sum, row) => sum + row.quantity, 0)).toBe(42);
  });

  it('runs with no period at all, which is the backend default rather than a client-chosen one', () => {
    const fixture = TestBed.createComponent(WasteReportPage);
    const component = fixture.componentInstance as unknown as { load: () => void };

    component.load();

    expect(destructionService.wasteReport).toHaveBeenLastCalledWith({
      fromDate: null,
      toDate: null,
      pharmacyLocationId: null,
    });
  });
});
