export type WarehouseType = 'MainWarehouse' | 'DepartmentalStore' | 'ColdStorage' | 'Quarantine';

export const WAREHOUSE_TYPE_OPTIONS: { label: string; value: WarehouseType }[] = [
  { label: 'Main Warehouse', value: 'MainWarehouse' },
  { label: 'Departmental Store', value: 'DepartmentalStore' },
  { label: 'Cold Storage', value: 'ColdStorage' },
  { label: 'Quarantine', value: 'Quarantine' },
];

export type TagSeverity = 'secondary' | 'info' | 'success' | 'warn' | 'danger';

/** PrimeNG p-tag severity per warehouse type, used on the warehouse list. */
export const WAREHOUSE_TYPE_SEVERITY: Record<WarehouseType, TagSeverity> = {
  MainWarehouse: 'info',
  DepartmentalStore: 'success',
  ColdStorage: 'secondary',
  Quarantine: 'danger',
};

export type StorageLocationType =
  | 'Normal'
  | 'Cold'
  | 'Controlled'
  | 'Quarantine'
  | 'Damaged'
  | 'Expired'
  | 'ReturnsHolding'
  | 'RecallHolding'
  | 'InTransit'
  | 'Staging';

export type StorageLocationLevel = 'Zone' | 'Rack' | 'Shelf' | 'Bin' | 'Logical';

export const STORAGE_LOCATION_TYPE_OPTIONS: StorageLocationType[] = [
  'Normal',
  'Cold',
  'Controlled',
  'Quarantine',
  'Damaged',
  'Expired',
  'ReturnsHolding',
  'RecallHolding',
  'InTransit',
  'Staging',
];

export const STORAGE_LOCATION_LEVEL_OPTIONS: StorageLocationLevel[] = ['Zone', 'Rack', 'Shelf', 'Bin', 'Logical'];

export interface Warehouse {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  isActive: boolean;
  type: WarehouseType;
  addressLine1: string | null;
  addressLine2: string | null;
  city: string | null;
  region: string | null;
  managerName: string | null;
  managerContact: string | null;
  capacityNotes: string | null;
  isDepartmentDestination: boolean;
  facilityId: string | null;
}


/**
 * A candidate location for a putaway, already ranked by the server. `categoryMatches` is the first
 * sort key, so a location restricted to this item's category outranks a bigger one that is not.
 */
export interface PutawaySuggestion {
  locationId: string;
  code: string;
  name: string;
  locationType: StorageLocationType;
  level: StorageLocationLevel;
  capacity: number | null;
  currentQuantity: number;
  remainingCapacity: number | null;
  categoryMatches: boolean;
}

export interface WarehouseLocation {
  id: string;
  warehouseId: string;
  parentLocationId: string | null;
  code: string;
  name: string;
  arabicName: string | null;
  locationType: StorageLocationType;
  level: StorageLocationLevel;
  capacity: number | null;
  allowedCategoryId: string | null;
  minTemperatureCelsius: number | null;
  maxTemperatureCelsius: number | null;
  securityClass: string | null;
  isActive: boolean;
}

export interface WarehouseDepthFields {
  type: WarehouseType;
  arabicName?: string | null;
  addressLine1?: string | null;
  addressLine2?: string | null;
  city?: string | null;
  region?: string | null;
  managerName?: string | null;
  managerContact?: string | null;
  capacityNotes?: string | null;
  isDepartmentDestination?: boolean;
  facilityId?: string | null;
}

export interface CreateWarehouseRequest extends WarehouseDepthFields {
  code: string;
  name: string;
}

export interface UpdateWarehouseRequest extends WarehouseDepthFields {
  name: string;
}

export interface StorageLocationFields {
  arabicName?: string | null;
  parentLocationId?: string | null;
  locationType?: StorageLocationType;
  level?: StorageLocationLevel;
  capacity?: number | null;
  allowedCategoryId?: string | null;
  minTemperatureCelsius?: number | null;
  maxTemperatureCelsius?: number | null;
  securityClass?: string | null;
}

export interface CreateWarehouseLocationRequest extends StorageLocationFields {
  code: string;
  name: string;
}

export interface UpdateWarehouseLocationRequest extends StorageLocationFields {
  name: string;
}

export interface PutawaySuggestion {
  locationId: string;
  code: string;
  name: string;
  locationType: StorageLocationType;
  level: StorageLocationLevel;
  capacity: number | null;
  currentQuantity: number;
  remainingCapacity: number | null;
  categoryMatches: boolean;
}
