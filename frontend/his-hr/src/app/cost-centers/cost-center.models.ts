export interface CostCenter {
  id: string;
  facilityId: string;
  facilityName: string;
  code: string;
  name: string;
  arabicName: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CreateCostCenterRequest {
  facilityId: string;
  code: string;
  name: string;
  arabicName: string | null;
}

export interface UpdateCostCenterRequest {
  id: string;
  name: string;
  arabicName: string | null;
}
