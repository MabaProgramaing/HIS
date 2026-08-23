/** `name` must match the GreenLand.Domain.Entities.Hr.OrgUnitType enum member exactly -- the API returns Type.ToString(). */
export const ORG_UNIT_TYPES = [
  { value: 1, name: 'Campus', label: 'Campus' },
  { value: 2, name: 'Building', label: 'Building' },
  { value: 3, name: 'Floor', label: 'Floor' },
  { value: 4, name: 'Division', label: 'Division' },
  { value: 5, name: 'Department', label: 'Department' },
  { value: 6, name: 'Section', label: 'Section' },
  { value: 7, name: 'Unit', label: 'Unit' },
  { value: 8, name: 'Ward', label: 'Ward' },
  { value: 9, name: 'Team', label: 'Team' },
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
