/** `name` must match the GreenLand.Domain.Entities.Hr.AssetType enum member exactly -- the API returns AssetType.ToString().
 * `translationKey` maps to `employeeAssets.types.*` in the i18n catalogs. */
export const ASSET_TYPES = [
  { value: 1, name: 'Laptop', translationKey: 'laptop' },
  { value: 2, name: 'Desktop', translationKey: 'desktop' },
  { value: 3, name: 'Phone', translationKey: 'phone' },
  { value: 4, name: 'Sim', translationKey: 'sim' },
  { value: 5, name: 'Badge', translationKey: 'badge' },
  { value: 6, name: 'AccessCard', translationKey: 'accessCard' },
  { value: 7, name: 'Keys', translationKey: 'keys' },
  { value: 8, name: 'Uniform', translationKey: 'uniform' },
  { value: 9, name: 'Locker', translationKey: 'locker' },
  { value: 10, name: 'MedicalEquipment', translationKey: 'medicalEquipment' },
  { value: 11, name: 'Vehicle', translationKey: 'vehicle' },
  { value: 12, name: 'Other', translationKey: 'other' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.AssetCondition enum member exactly -- the API returns Condition.ToString().
 * `translationKey` maps to `employeeAssets.conditions.*` in the i18n catalogs. */
export const ASSET_CONDITIONS = [
  { value: 1, name: 'New', translationKey: 'new' },
  { value: 2, name: 'Good', translationKey: 'good' },
  { value: 3, name: 'Fair', translationKey: 'fair' },
  { value: 4, name: 'Poor', translationKey: 'poor' },
  { value: 5, name: 'Damaged', translationKey: 'damaged' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.EmployeeAssetStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `employeeAssets.statuses.*` in the i18n catalogs. */
export const ASSET_STATUSES = [
  { name: 'Issued', translationKey: 'issued' },
  { name: 'Returned', translationKey: 'returned' },
] as const;

export interface EmployeeAsset {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  assetType: string;
  assetName: string | null;
  serialNumber: string | null;
  issueDate: string;
  condition: string;
  returnDueDate: string | null;
  status: string;
  returnDate: string | null;
  returnCondition: string | null;
  notes: string | null;
  createdAt: string;
}

export interface IssueEmployeeAssetRequest {
  employeeId: string;
  assetType: number;
  issueDate: string;
  condition: number;
  assetName: string | null;
  serialNumber: string | null;
  returnDueDate: string | null;
  notes: string | null;
}

export interface RecordAssetReturnRequest {
  returnDate: string;
  returnCondition: number;
  notes: string | null;
}
