export interface SalesTerritory {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}

export interface CreateSalesTerritoryRequest {
  code: string;
  name: string;
}

export interface TerritoryPerformance {
  salesTerritoryId: string;
  code: string;
  name: string;
  fiscalPeriodId: string;
  salespersonCount: number;
  invoiceCount: number;
  revenue: number;
}
