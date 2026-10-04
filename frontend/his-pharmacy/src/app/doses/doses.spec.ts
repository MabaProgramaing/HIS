import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { DoseDisposition, hoursOverdue, overdueTone } from './doses.models';
import { DosesPage } from './doses.page';
import { DosesService } from './doses.service';

function dose(overrides: Partial<DoseDisposition> = {}): DoseDisposition {
  return {
    id: 'dose-1',
    medicationAdministrationId: 'admin-1',
    pharmacyOrderId: 'order-1',
    patientId: 'patient-1',
    patientName: 'Test Patient',
    mrn: 'MRN-1',
    wardId: 'ward-1',
    wardName: 'Medical',
    medicationDisplay: 'Morphine 10 mg',
    scheduledAt: '2026-06-01T08:00:00Z',
    administrationStatus: 'Refused',
    recordedAt: '2026-06-01T08:05:00Z',
    action: 'Outstanding',
    actionAt: null,
    pharmacyReturnId: null,
    notes: null,
    needsReconciliation: true,
    ...overrides,
  };
}

interface PageInternals {
  rows(): DoseDisposition[];
  pending: Record<string, string | null>;
  record(row: DoseDisposition): void;
  setWindow(minutes: number | null): void;
}

describe('dose ageing (HIS-094)', () => {
  const scheduled = '2026-06-01T08:00:00Z';

  it('counts whole hours since the dose was due', () => {
    expect(hoursOverdue(scheduled, new Date('2026-06-01T08:30:00Z'))).toBe(0);
    expect(hoursOverdue(scheduled, new Date('2026-06-01T11:00:00Z'))).toBe(3);

    // A clock that has not reached the dose yet is not negative hours overdue.
    expect(hoursOverdue(scheduled, new Date('2026-06-01T07:00:00Z'))).toBe(0);
  });

  it('tones a dose left over a shift differently from one left an hour', () => {
    // By the end of a shift nobody remembers whether it went in a pocket or a sharps bin.
    expect(overdueTone(9)).toBe('danger');
    expect(overdueTone(3)).toBe('warn');
    expect(overdueTone(1)).toBe('secondary');
  });
});

describe('DosesPage (HIS-094)', () => {
  let recordDisposition: jest.Mock;
  let toReconcile: jest.Mock;
  let warning: jest.Mock;

  function configure(rows: DoseDisposition[], canReconcile = true) {
    recordDisposition = jest.fn().mockReturnValue(of({ id: 'dose-1' }));
    toReconcile = jest.fn().mockReturnValue(of(rows));
    warning = jest.fn();

    TestBed.configureTestingModule({
      imports: [DosesPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: DosesService,
          // The board reads three lists now (HIS-170); these tests are about the reconciliation one.
          useValue: {
            toReconcile,
            recordDisposition,
            summary: () => of(null),
            firstDose: () => of([]),
            missed: () => of([]),
          },
        },
        {
          // No query parameters: the board opens on the reconciliation list, which is what these
          // tests exercise. The deep-link cases live in the HIS-170 spec beside this one.
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap({}) } },
        },
        { provide: PermissionService, useValue: { hasPermission: () => canReconcile } },
        { provide: ToastService, useValue: { success: jest.fn(), error: jest.fn(), warning } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    }).overrideComponent(DosesPage, { set: { template: '', imports: [] } });
  }

  async function page(rows: DoseDisposition[], canReconcile = true): Promise<PageInternals> {
    configure(rows, canReconcile);
    await TestBed.compileComponents();
    return TestBed.createComponent(DosesPage).componentInstance as unknown as PageInternals;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('lists the doses nobody has accounted for', async () => {
    const component = await page([dose()]);

    expect(component.rows()).toHaveLength(1);
    expect(toReconcile).toHaveBeenCalledWith(null, 60);
  });

  it('sends the chosen disposition for that row only', async () => {
    const component = await page([dose(), dose({ id: 'dose-2', medicationAdministrationId: 'admin-2' })]);

    component.pending['dose-2'] = 'Wasted';
    component.record(dose({ id: 'dose-2' }));

    expect(recordDisposition).toHaveBeenCalledWith('dose-2', { action: 'Wasted' });
  });

  it('refuses to clear a row as returned without the return that moved the stock', async () => {
    const component = await page([dose()]);

    component.pending['dose-1'] = 'Returned';
    component.record(dose());

    // Saying "returned" here would clear the worklist and leave the medicine unaccounted for.
    expect(recordDisposition).not.toHaveBeenCalled();
    expect(warning).toHaveBeenCalled();
  });

  it('does nothing until an action is chosen', async () => {
    const component = await page([dose()]);

    component.record(dose());

    expect(recordDisposition).not.toHaveBeenCalled();
  });

  it('re-reads the worklist when the chase window changes', async () => {
    const component = await page([dose()]);

    component.setWindow(180);

    expect(toReconcile).toHaveBeenLastCalledWith(null, 180);
  });
});
