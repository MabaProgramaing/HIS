export interface SalesTeam {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}

export interface CreateSalesTeamRequest {
  code: string;
  name: string;
}

export interface TeamPerformance {
  salesTeamId: string;
  code: string;
  name: string;
  fiscalPeriodId: string;
  salespersonCount: number;
  invoiceCount: number;
  revenue: number;
}
