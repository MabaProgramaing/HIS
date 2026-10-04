import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { LocationService } from '../locations/location.service';
import { MedicationService } from '../medications/medication.service';
import { ShortageBoardPage } from './shortage-board.page';
import { ProjectedShortage, ProjectedShortageRow, projectionTone } from './shortage.models';
import { ShortageService } from './shortage.service';

function projectionRow(overrides: Partial<ProjectedShortageRow> = {}): ProjectedShortageRow {
  return {
    medicationConceptId: 'concept-1',
    medicationName: 'Vancomycin 1 g',
    inventoryItemId: 'item-1',
    warehouseId: 'wh-1',
    availableQuantity: 40,
    reservedQuantity: 5,
    openDemandQuantity: 20,
    unreservedDemandQuantity: 15,
    openInboundQuantity: 100,
    projectedSupply: 125,
    averageDailyConsumption: 25,
    daysUntilShortage: 5,
    grade: 'Soon',
    hasDeclaredShortage: false,
    explanation: 'Five days of cover at 25 a day, with 100 inbound.',
    ...overrides,
  };
}

const report: ProjectedShortage = {
  pharmacyLocationId: 'loc-1',
  horizonDays: 30,
  alreadyShortCount: 1,
  imminentCount: 2,
  soonCount: 3,
  unknownCount: 4,
  rows: [
    projectionRow({ grade: 'AlreadyShort', daysUntilShortage: 0, projectedSupply: 0 }),
    projectionRow({ inventoryItemId: 'item-2', grade: 'Unknown', daysUntilShortage: null, averageDailyConsumption: 0 }),
  ],
};

describe('projectionTone (HIS-170)', () => {
  it('tones an existing shortage as a fault and an imminent one as a warning', () => {
    expect(projectionTone('AlreadyShort')).toBe('danger');
    expect(projectionTone('Imminent')).toBe('warn');
    expect(projectionTone('Covered')).toBe('success');
  });

  it('does NOT tone "no rate to project from" as covered', () => {
    // Unknown is not a mild grade: it means there is no measured rate, so the item is unranked rather
    // than safe. Toning it green would hide exactly the items nobody has data for.
    expect(projectionTone('Unknown')).not.toBe('success');
    expect(projectionTone('Soon')).not.toBe('success');
  });
});

describe('ShortageBoardPage projection (HIS-170)', () => {
  const shortageService = {
    board: jest.fn(() => of([])),
    projection: jest.fn(() => of(report)),
  };

  interface Board {
    projection(): ProjectedShortage | null;
    projectionLocationId(): string | null;
    onProjectionLocationChange(id: string | null): void;
  }

  beforeEach(async () => {
    shortageService.board.mockClear();
    shortageService.projection.mockClear();

    await TestBed.resetTestingModule()
      .configureTestingModule({
        imports: [ShortageBoardPage],
        providers: [
          provideHttpClient(),
          provideHttpClientTesting(),
          { provide: ShortageService, useValue: shortageService },
          { provide: LocationService, useValue: { list: () => of([]) } },
          { provide: MedicationService, useValue: { search: () => of([]) } },
          { provide: PermissionService, useValue: { hasPermission: () => true } },
          { provide: ToastService, useValue: { success: jest.fn(), error: jest.fn() } },
          {
            provide: TranslateService,
            useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
          },
        ],
      })
      .overrideComponent(ShortageBoardPage, { set: { template: '', imports: [] } })
      .compileComponents();
  });

  it('asks for no projection until a location is chosen', () => {
    // There is no all-locations projection -- the endpoint takes a non-nullable location id -- so
    // requesting one on open would be a guaranteed 400, and showing an empty table would read as
    // "nothing at risk".
    const component = TestBed.createComponent(ShortageBoardPage).componentInstance as unknown as Board;

    expect(shortageService.projection).not.toHaveBeenCalled();
    expect(component.projection()).toBeNull();
    expect(component.projectionLocationId()).toBeNull();
  });

  it('reads the projection for the chosen location, without re-reading the board above it', () => {
    const component = TestBed.createComponent(ShortageBoardPage).componentInstance as unknown as Board;

    const boardCallsBefore = shortageService.board.mock.calls.length;

    component.onProjectionLocationChange('loc-1');

    expect(shortageService.projection).toHaveBeenCalledWith('loc-1');
    expect(component.projection()?.horizonDays).toBe(30);

    // Two tables, two questions: choosing a location for one must not refresh the other.
    expect(shortageService.board.mock.calls.length).toBe(boardCallsBefore);
  });

  it('clears the projection when the location is cleared, rather than leaving a stale reading', () => {
    const component = TestBed.createComponent(ShortageBoardPage).componentInstance as unknown as Board;

    component.onProjectionLocationChange('loc-1');
    expect(component.projection()).not.toBeNull();

    component.onProjectionLocationChange(null);

    // A projection belongs to one store's shelves. Showing the last one under "no location" would be
    // a reading attributed to the wrong place.
    expect(component.projection()).toBeNull();
  });

  it('keeps the unknown count separate from the graded ones', () => {
    const component = TestBed.createComponent(ShortageBoardPage).componentInstance as unknown as Board;

    component.onProjectionLocationChange('loc-1');

    const loaded = component.projection();

    // Four kinds with no rate to project from are not four covered items, and the header states them
    // on their own for that reason.
    expect(loaded?.unknownCount).toBe(4);
    expect(loaded?.rows.find((row) => row.grade === 'Unknown')?.daysUntilShortage).toBeNull();
  });
});
