import { FacilityBed, FacilitySpace, OCCUPANCY_COLORS, SPACE_TYPE_COLORS, bedSummary, markerColor, matchesSpace } from './hospital-map.models';

function space(overrides: Partial<FacilitySpace> = {}): FacilitySpace {
  return {
    id: 'id', floorCode: 'F1', code: 'F1-628', drawingNumber: '628', nameEn: 'Patient Room', nameAr: 'غرفة مرضى',
    type: 'PatientRoom', areaM2: 22.85, anchorX: 1, anchorY: 2, sourceNote: null, roomId: null, ward: null, beds: [],
    ...overrides,
  };
}

const bed = (status: FacilityBed['status']): FacilityBed => ({ id: status + Math.random(), code: 'A', status });

describe('bedSummary', () => {
  it('reads a room with no beds as no occupancy at all', () => {
    expect(bedSummary([]).occupancy).toBe('none');
  });

  it('distinguishes free, partly free, full and closed rooms', () => {
    expect(bedSummary([bed('Available'), bed('Available')]).occupancy).toBe('free');
    expect(bedSummary([bed('Available'), bed('Occupied')]).occupancy).toBe('partial');
    expect(bedSummary([bed('Occupied'), bed('OutOfService')]).occupancy).toBe('full');
    expect(bedSummary([bed('OutOfService')]).occupancy).toBe('closed');
  });

  it('counts each status', () => {
    expect(bedSummary([bed('Available'), bed('Occupied'), bed('Occupied'), bed('OutOfService')])).toEqual({
      total: 4, available: 1, occupied: 2, outOfService: 1, occupancy: 'partial',
    });
  });
});

describe('markerColor', () => {
  it('colours a ward room by its beds and any other space by its use', () => {
    expect(markerColor(space({ beds: [bed('Occupied')] }))).toBe(OCCUPANCY_COLORS.full);
    expect(markerColor(space({ type: 'Pharmacy' }))).toBe(SPACE_TYPE_COLORS.Pharmacy);
  });
});

describe('matchesSpace', () => {
  it('matches code, plan number and either name, ignoring case and Arabic hamza forms', () => {
    const room = space({ nameAr: 'غرفة الأدوية', nameEn: 'Medication Room', code: 'F1-612', drawingNumber: '612' });
    expect(matchesSpace(room, 'f1-612')).toBe(true);
    expect(matchesSpace(room, '612')).toBe(true);
    expect(matchesSpace(room, 'medication')).toBe(true);
    expect(matchesSpace(room, 'الادوية')).toBe(true);
    expect(matchesSpace(room, 'x-ray')).toBe(false);
    expect(matchesSpace(room, '  ')).toBe(true);
  });
});
