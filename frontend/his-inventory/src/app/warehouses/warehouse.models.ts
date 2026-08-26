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
}

export interface WarehouseLocation {
  id: string;
  warehouseId: string;
  code: string;
  name: string;
  arabicName: string | null;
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
}

export interface CreateWarehouseRequest extends WarehouseDepthFields {
  code: string;
  name: string;
}

export interface UpdateWarehouseRequest extends WarehouseDepthFields {
  name: string;
}

export interface CreateWarehouseLocationRequest {
  code: string;
  name: string;
  arabicName?: string | null;
}

export interface UpdateWarehouseLocationRequest {
  name: string;
  arabicName?: string | null;
}
