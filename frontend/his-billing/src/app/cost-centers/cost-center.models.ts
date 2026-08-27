export interface CostCenter {
  id: string;
  code: string;
  name: string;
  parentCostCenterId: string | null;
  isActive: boolean;
}

export interface CreateCostCenterRequest {
  code: string;
  name: string;
  parentCostCenterId: string | null;
}
