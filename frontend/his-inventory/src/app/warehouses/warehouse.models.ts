export interface Warehouse {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}

export interface WarehouseLocation {
  id: string;
  warehouseId: string;
  code: string;
  name: string;
  isActive: boolean;
}

export interface CreateWarehouseRequest {
  code: string;
  name: string;
}

export interface CreateWarehouseLocationRequest {
  code: string;
  name: string;
}
