export interface ProfitCenter {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}

export interface CreateProfitCenterRequest {
  code: string;
  name: string;
}
