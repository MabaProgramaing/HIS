import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { LocationService } from '../locations/location.service';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { ShortageBoardPage } from './shortage-board.page';
import { MedicationShortage, ShortageBoardRow } from './shortage.models';
import { ShortageService } from './shortage.service';
import { MedicationService } from '../medications/medication.service';
import { coverSortValue, coverTone } from './stock-cover';

function shortage(id: string, name: string): MedicationShortage {
  return {
    id,
    medicationConceptId: `concept-${id}`,
    medicationName: name,
    medicationCode: id.toUpperCase(),
    medicationProductId: null,
    productBrandName: null,
    pharmacyLocationId: null,
    pharmacyLocationName: null,
    severity: 'Critical',
    startDate: '2026-06-01',
    endDate: null,
    expectedResolutionDate: null,
    reasonItemId: 'reason',
    reasonName: 'Supply interruption',
    source: null,
    guidance: null,
    declaredByUserId: 'user',
    declaredByName: 'Pat Pharm',
    declaredAt: '2026-06-01T00:00:00Z',
    isResolved: false,
    alternatives: [],
  };
}

function row(id: string, coverDays: number | null, supplierLeadTimeDays: number | null): ShortageBoardRow {
  return {
    shortage: shortage(id, `Medication ${id}`),
    onHandQuantity: 40,
    openOrderCount: 1,
    affectedPatientCount: 1,
    hasUsableAlternative: false,
    coverDays,
    supplierLeadTimeDays,
    coverStatus: coverDays === null ? 'Covered' : supplierLeadTimeDays === null ? 'Unknown' : coverDays < supplierLeadTimeDays ? 'Short' : 'Covered',
  };
}

describe('ShortageBoardPage (cover columns, HIS-052)', () => {
  const rows = [row('a', 20, 10), row('b', null, null), row('c', 3, 7), row('d', 12, null)];

  const update = jest.fn(() => of(undefined));

  beforeEach(async () => {
    update.mockClear();
    await TestBed.configureTestingModule({
      imports: [ShortageBoardPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ShortageService,
          // The projection is a second table on this page now (HIS-170) and needs a location before it
          // asks for anything; these tests are about the declared-shortage board above it.
          useValue: { board: () => of(rows.map((r) => ({ ...r }))), projection: () => of(null), update },
        },
        { provide: LocationService, useValue: { list: () => of([]) } },
        { provide: MedicationService, useValue: { search: () => of([]) } },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        { provide: ToastService, useValue: { error: jest.fn(), success: jest.fn() } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    })
      .overrideComponent(ShortageBoardPage, { set: { template: '', imports: [] } })
      .compileComponents();
  });

  it('shows the board rows Inventory scored', () => {
    const fixture = TestBed.createComponent(ShortageBoardPage);
    const component = fixture.componentInstance as unknown as { rows: () => ShortageBoardRow[] };

    expect(component.rows().map((r) => r.coverStatus)).toEqual(['Covered', 'Covered', 'Short', 'Unknown']);
  });

  it('sorts cover shortest first and keeps rows without a figure last either way', () => {
    const fixture = TestBed.createComponent(ShortageBoardPage);
    const component = fixture.componentInstance as unknown as {
      sortRows: (event: { field?: string; order?: number; data?: ShortageBoardRow[] }) => void;
    };

    const ascending = rows.map((r) => ({ ...r }));
    component.sortRows({ field: 'coverDays', order: 1, data: ascending });
    expect(ascending.map((r) => r.shortage.id)).toEqual(['c', 'd', 'a', 'b']);

    const descending = rows.map((r) => ({ ...r }));
    component.sortRows({ field: 'coverDays', order: -1, data: descending });
    expect(descending.map((r) => r.shortage.id)).toEqual(['a', 'd', 'c', 'b']);

    const byLeadTime = rows.map((r) => ({ ...r }));
    component.sortRows({ field: 'supplierLeadTimeDays', order: 1, data: byLeadTime });
    expect(byLeadTime.map((r) => r.shortage.id)).toEqual(['c', 'a', 'b', 'd']);
  });

  it('maps the status onto the traffic light and orders missing figures last', () => {
    expect(coverTone('Covered')).toBe('success');
    expect(coverTone('Tight')).toBe('warn');
    expect(coverTone('Short')).toBe('danger');
    expect(coverTone('Unknown')).toBe('secondary');
    expect(coverSortValue(null)).toBeGreaterThan(coverSortValue(9999));
  });

  it('edits a declared shortage in place: medicine and start date stay, the rest is sent', () => {
    const fixture = TestBed.createComponent(ShortageBoardPage);
    const component = fixture.componentInstance as unknown as {
      openEdit: (row: ShortageBoardRow) => void;
      severity: { set: (v: string) => void };
      guidance: { set: (v: string) => void };
      expectedResolution: { set: (v: Date | null) => void };
      canDeclare: () => boolean;
      save: () => void;
      declareVisible: () => boolean;
    };
    const target = { ...row('a', 20, 10), shortage: { ...shortage('a', 'Medication a'), expectedResolutionDate: '2026-07-01', guidance: 'Use b' } };

    component.openEdit(target);
    expect(component.declareVisible()).toBe(true);
    expect(component.canDeclare()).toBe(true);

    component.severity.set('Unavailable');
    component.guidance.set('  Use c instead  ');
    component.expectedResolution.set(new Date(2026, 7, 15));
    component.save();

    expect(update).toHaveBeenCalledWith('a', {
      severity: 'Unavailable',
      reasonItemId: 'reason',
      expectedResolutionDate: '2026-08-15',
      source: null,
      guidance: 'Use c instead',
    });
    expect(component.declareVisible()).toBe(false);
  });
});
