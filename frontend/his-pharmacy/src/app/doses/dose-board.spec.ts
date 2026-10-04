import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { DoseBoardList, FirstDoseItem, MissedDoseItem, doseBoardList } from './doses.models';
import { DosesPage } from './doses.page';
import { DosesService } from './doses.service';

function firstDose(overrides: Partial<FirstDoseItem> = {}): FirstDoseItem {
  return {
    id: 'fd-1',
    pharmacyOrderId: 'order-1',
    patientId: 'patient-1',
    patientName: 'Test Patient',
    patientMrn: 'MRN-1',
    medicationDisplay: 'Vancomycin 1 g',
    priority: 'Urgent',
    stage: 'AwaitingAdministration',
    isPharmacySide: false,
    verifiedAt: '2026-06-01T08:00:00Z',
    dispensedAt: '2026-06-01T08:10:00Z',
    deliveredAt: '2026-06-01T08:20:00Z',
    administeredAt: null,
    elapsedMinutes: 95,
    slaMinutes: 60,
    isSlaBreached: true,
    breachedAt: '2026-06-01T09:00:00Z',
    escalatedAt: '2026-06-01T09:05:00Z',
    resolvedAt: null,
    closureReason: null,
    wardId: 'ward-1',
    wardName: 'Medical',
    bedLabel: 'Bed 4',
    ...overrides,
  };
}

function missedDose(overrides: Partial<MissedDoseItem> = {}): MissedDoseItem {
  return {
    medicationAdministrationId: 'md-1',
    patientId: 'patient-2',
    patientName: 'Second Patient',
    patientMrn: 'MRN-2',
    medicationOrderId: 'mo-1',
    medicationName: 'Paracetamol 1 g',
    dose: '1 g',
    scheduledAt: '2026-06-01T06:00:00Z',
    minutesLate: 140,
    pharmacyOrderId: 'order-2',
    hasUndeliveredDispense: true,
    wardId: 'ward-1',
    wardName: 'Medical',
    bedLabel: 'Bed 9',
    ...overrides,
  };
}

describe('doseBoardList (HIS-170)', () => {
  it('accepts the three lists the board has', () => {
    expect(doseBoardList('reconcile')).toBe<DoseBoardList>('reconcile');
    expect(doseBoardList('firstDose')).toBe<DoseBoardList>('firstDose');
    expect(doseBoardList('missed')).toBe<DoseBoardList>('missed');
  });

  it('falls back to the reconciliation list for anything else', () => {
    // A deep link is a string from outside: a stale link, a typo or a hand-edited URL must land on a
    // real list rather than on a blank page with no table at all.
    expect(doseBoardList('firstdose')).toBe<DoseBoardList>('reconcile');
    expect(doseBoardList('')).toBe<DoseBoardList>('reconcile');
    expect(doseBoardList(null)).toBe<DoseBoardList>('reconcile');
  });
});

describe('DosesPage board (HIS-170)', () => {
  const dosesService = {
    toReconcile: jest.fn(() => of([])),
    recordDisposition: jest.fn(() => of({ id: 'x' })),
    summary: jest.fn(() => of(null)),
    firstDose: jest.fn(() => of([firstDose(), firstDose({ id: 'fd-2', isSlaBreached: false })])),
    missed: jest.fn(() => of([missedDose()])),
  };

  async function setup(params: Record<string, string> = {}): Promise<void> {
    Object.values(dosesService).forEach((fn) => fn.mockClear());

    await TestBed.resetTestingModule()
      .configureTestingModule({
        imports: [DosesPage],
        providers: [
          provideHttpClient(),
          provideHttpClientTesting(),
          { provide: DosesService, useValue: dosesService },
          { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(params) } } },
          { provide: PermissionService, useValue: { hasPermission: () => true } },
          { provide: ToastService, useValue: { success: jest.fn(), error: jest.fn(), warning: jest.fn() } },
          {
            provide: TranslateService,
            useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
          },
        ],
      })
      .overrideComponent(DosesPage, { set: { template: '', imports: [] } })
      .compileComponents();
  }

  interface Board {
    list(): DoseBoardList;
    highlightId(): string | null;
    firstDoses(): FirstDoseItem[];
    missed(): MissedDoseItem[];
    firstDoseBreachCount(): number;
    showList(list: DoseBoardList): void;
    onBreachedOnlyChange(value: boolean): void;
  }

  it('reads all three lists on open', async () => {
    await setup();
    TestBed.createComponent(DosesPage);

    expect(dosesService.toReconcile).toHaveBeenCalled();
    expect(dosesService.firstDose).toHaveBeenCalled();
    expect(dosesService.missed).toHaveBeenCalled();
  });

  it('opens on the list an escalation deep-linked to, and highlights the row it named', async () => {
    // The acceptance's "an escalation notification deep-links to the board". Landing on the default
    // list would make the reader navigate to the thing the notification was already about.
    await setup({ list: 'firstDose', id: 'fd-2' });

    const component = TestBed.createComponent(DosesPage).componentInstance as unknown as Board;

    expect(component.list()).toBe<DoseBoardList>('firstDose');
    expect(component.highlightId()).toBe('fd-2');
  });

  it('drops the highlight when the reader switches list by hand', async () => {
    // The emphasis belongs to the link that asked for it; leaving it on would mark a row for a reason
    // nobody can see any more.
    await setup({ list: 'firstDose', id: 'fd-2' });

    const component = TestBed.createComponent(DosesPage).componentInstance as unknown as Board;

    component.showList('missed');

    expect(component.list()).toBe<DoseBoardList>('missed');
    expect(component.highlightId()).toBeNull();
  });

  it('lands on the reconciliation list when the link names a list that does not exist', async () => {
    await setup({ list: 'nonsense' });

    const component = TestBed.createComponent(DosesPage).componentInstance as unknown as Board;

    expect(component.list()).toBe<DoseBoardList>('reconcile');
  });

  it('counts only unresolved breaches on the first-dose badge', async () => {
    // A resolved breach is history, and a badge that counts history never goes down -- which is how a
    // badge gets ignored.
    await setup();

    const component = TestBed.createComponent(DosesPage).componentInstance as unknown as Board;

    expect(component.firstDoses().length).toBe(2);
    expect(component.firstDoseBreachCount()).toBe(1);
  });

  it('does not count a breach that has been resolved', async () => {
    dosesService.firstDose.mockReturnValueOnce(
      of([firstDose({ isSlaBreached: true, resolvedAt: '2026-06-01T10:00:00Z' })]),
    );

    await setup();
    // The mock above is consumed by this construction.
    dosesService.firstDose.mockReturnValueOnce(
      of([firstDose({ isSlaBreached: true, resolvedAt: '2026-06-01T10:00:00Z' })]),
    );

    const component = TestBed.createComponent(DosesPage).componentInstance as unknown as Board;

    expect(component.firstDoseBreachCount()).toBe(0);
  });

  it('re-reads only the first-dose list when its filter changes', async () => {
    await setup();

    const component = TestBed.createComponent(DosesPage).componentInstance as unknown as Board;

    const missedCallsBefore = dosesService.missed.mock.calls.length;

    component.onBreachedOnlyChange(true);

    expect(dosesService.firstDose).toHaveBeenLastCalledWith({ breachedOnly: true });
    expect(dosesService.missed.mock.calls.length).toBe(missedCallsBefore);
  });

  it('asks the missed list for the same window the reconciliation list uses', async () => {
    // Both are asking "how late is late enough to chase?" of the same ward round, so one control
    // driving two lists is the honest arrangement rather than a coincidence.
    await setup();
    TestBed.createComponent(DosesPage);

    expect(dosesService.missed).toHaveBeenCalledWith({ windowMinutes: 60 });
  });
});
