/** The hospital building as the API returns it for the 3D map (GET /facility/layout). */
export interface FacilityBed {
  id: string;
  code: string;
  status: 'Available' | 'Occupied' | 'OutOfService' | string;
}

export interface FacilityWardRef {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
}

export interface FacilitySpace {
  id: string;
  floorCode: string;
  code: string;
  drawingNumber: string | null;
  nameEn: string;
  nameAr: string;
  type: FacilitySpaceType;
  areaM2: number | null;
  anchorX: number;
  anchorY: number;
  sourceNote: string | null;
  roomId: string | null;
  ward: FacilityWardRef | null;
  beds: FacilityBed[];
}

export interface FacilityFloor {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string;
  level: number;
  elevationM: number;
  heightM: number;
  hasPlan: boolean;
  planOriginX: number;
  planOriginY: number;
  planWidthM: number;
  planHeightM: number;
  /** [x1, y1, x2, y2] in metres. */
  walls: number[][];
}

export interface FacilityLayout {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string;
  source: string | null;
  floors: FacilityFloor[];
  spaces: FacilitySpace[];
}

export const FACILITY_SPACE_TYPES = [
  'PatientRoom', 'Isolation', 'NurseStation', 'Clinic', 'Therapy', 'Diagnostic', 'Pharmacy', 'Office',
  'StaffArea', 'Waiting', 'Circulation', 'VerticalCirculation', 'Toilet', 'Storage', 'Utility',
  'FoodService', 'Prayer', 'Recreation', 'Workshop', 'Outdoor',
] as const;

export type FacilitySpaceType = (typeof FACILITY_SPACE_TYPES)[number];

/** Marker colour per use. Clinical spaces are saturated, back-of-house is muted, so the eye lands on care. */
export const SPACE_TYPE_COLORS: Record<FacilitySpaceType, string> = {
  PatientRoom: '#2e7d32',
  Isolation: '#c62828',
  NurseStation: '#6a1b9a',
  Clinic: '#1565c0',
  Therapy: '#00838f',
  Diagnostic: '#ef6c00',
  Pharmacy: '#ad1457',
  Office: '#5d4037',
  StaffArea: '#795548',
  Waiting: '#0277bd',
  Circulation: '#90a4ae',
  VerticalCirculation: '#607d8b',
  Toilet: '#4fc3f7',
  Storage: '#a1887f',
  Utility: '#8d6e63',
  FoodService: '#f9a825',
  Prayer: '#558b2f',
  Recreation: '#d81b60',
  Workshop: '#6d4c41',
  Outdoor: '#9ccc65',
};

/** Spaces a map user picks from; the rest (shafts, basins, corridors) are still drawn and searchable. */
export const MINOR_SPACE_TYPES: ReadonlySet<FacilitySpaceType> = new Set(['Toilet', 'Circulation', 'VerticalCirculation']);

export type Occupancy = 'none' | 'free' | 'partial' | 'full' | 'closed';

export interface BedSummary {
  total: number;
  available: number;
  occupied: number;
  outOfService: number;
  occupancy: Occupancy;
}

export function bedSummary(beds: FacilityBed[]): BedSummary {
  const available = beds.filter((b) => b.status === 'Available').length;
  const occupied = beds.filter((b) => b.status === 'Occupied').length;
  const outOfService = beds.filter((b) => b.status === 'OutOfService').length;
  const total = beds.length;
  const occupancy: Occupancy =
    total === 0 ? 'none'
    : outOfService === total ? 'closed'
    : available === 0 ? 'full'
    : occupied === 0 ? 'free'
    : 'partial';
  return { total, available, occupied, outOfService, occupancy };
}

export const OCCUPANCY_COLORS: Record<Exclude<Occupancy, 'none'>, string> = {
  free: '#2e7d32',
  partial: '#f9a825',
  full: '#c62828',
  closed: '#9e9e9e',
};

/** The colour a space's marker takes: bed rooms show their occupancy, everything else its use. */
export function markerColor(space: FacilitySpace): string {
  const summary = bedSummary(space.beds);
  return summary.occupancy === 'none' ? SPACE_TYPE_COLORS[space.type] ?? '#78909c' : OCCUPANCY_COLORS[summary.occupancy];
}

export function spaceName(space: FacilitySpace, lang: string): string {
  return lang === 'ar' ? space.nameAr : space.nameEn;
}

export function floorName(floor: FacilityFloor, lang: string): string {
  return lang === 'ar' ? floor.nameAr : floor.nameEn;
}

/** Case- and diacritic-insensitive match on code, number and both names. */
export function matchesSpace(space: FacilitySpace, query: string): boolean {
  const q = normalize(query);
  if (!q) return true;
  return [space.code, space.drawingNumber ?? '', space.nameEn, space.nameAr].some((value) => normalize(value).includes(q));
}

function normalize(value: string): string {
  return value
    .toLowerCase()
    .normalize('NFD')
    .replace(/[̀-ًͯ-ٟ]/g, '')
    .replace(/[أإآ]/g, 'ا')
    .trim();
}
