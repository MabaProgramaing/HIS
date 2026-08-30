/** `name` must match the GreenLand.Domain.Entities.Hr.OrgUnitType enum member exactly -- the API returns Type.ToString().
 * `translationKey` maps to `orgUnits.types.*` in the i18n catalogs. */
export const ORG_UNIT_TYPES = [
  { value: 1, name: 'Campus', translationKey: 'campus' },
  { value: 2, name: 'Building', translationKey: 'building' },
  { value: 3, name: 'Floor', translationKey: 'floor' },
  { value: 4, name: 'Division', translationKey: 'division' },
  { value: 5, name: 'Department', translationKey: 'department' },
  { value: 6, name: 'Section', translationKey: 'section' },
  { value: 7, name: 'Unit', translationKey: 'unit' },
  { value: 8, name: 'Ward', translationKey: 'ward' },
  { value: 9, name: 'Team', translationKey: 'team' },
] as const;

export interface OrgUnit {
  id: string;
  facilityId: string;
  facilityName: string;
  parentId: string | null;
  parentName: string | null;
  code: string;
  name: string;
  arabicName: string | null;
  type: string;
  costCenterId: string | null;
  costCenterName: string | null;
  isActive: boolean;
  createdAt: string;
  headEmployeeId: string | null;
  headEmployeeName: string | null;
}

export interface CreateOrgUnitRequest {
  facilityId: string;
  code: string;
  name: string;
  type: number;
  parentId: string | null;
  costCenterId: string | null;
  arabicName: string | null;
}

export interface UpdateOrgUnitRequest {
  id: string;
  name: string;
  type: number;
  costCenterId: string | null;
  arabicName: string | null;
}

export interface OrgUnitParentHistoryEntry {
  id: string;
  parentId: string | null;
  parentName: string | null;
  effectiveFrom: string;
}
