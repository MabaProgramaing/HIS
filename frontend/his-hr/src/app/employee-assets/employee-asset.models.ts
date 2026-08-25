/** `value` must match GreenLand.Domain.Entities.Hr.AssetType. */
export const ASSET_TYPES = [
  { value: 1, label: 'Laptop' },
  { value: 2, label: 'Desktop' },
  { value: 3, label: 'Phone' },
  { value: 4, label: 'SIM' },
  { value: 5, label: 'Badge' },
  { value: 6, label: 'Access Card' },
  { value: 7, label: 'Keys' },
  { value: 8, label: 'Uniform' },
  { value: 9, label: 'Locker' },
  { value: 10, label: 'Medical Equipment' },
  { value: 11, label: 'Vehicle' },
  { value: 12, label: 'Other' },
] as const;

/** `value` must match GreenLand.Domain.Entities.Hr.AssetCondition. */
export const ASSET_CONDITIONS = [
  { value: 1, label: 'New' },
  { value: 2, label: 'Good' },
  { value: 3, label: 'Fair' },
  { value: 4, label: 'Poor' },
  { value: 5, label: 'Damaged' },
] as const;

export const ASSET_STATUSES = ['Issued', 'Returned'];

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
