export interface Salesperson {
  id: string;
  code: string;
  name: string;
  email: string | null;
  commissionPercentage: number;
  salesTerritoryId: string | null;
  salesTerritoryCode: string | null;
  salesTeamId: string | null;
  salesTeamCode: string | null;
  isActive: boolean;
}

export interface CreateSalespersonRequest {
  code: string;
  name: string;
  email: string | null;
  commissionPercentage: number;
}

export interface SalespersonPerformance {
  salespersonId: string;
  code: string;
  name: string;
  fiscalPeriodId: string;
  invoiceCount: number;
  revenue: number;
  commissionPercentage: number;
  commission: number;
}

export interface SalesTarget {
  id: string;
  salespersonId: string;
  fiscalPeriodId: string;
  fiscalPeriodName: string;
  targetAmount: number;
}

export interface CreateSalesTargetRequest {
  fiscalPeriodId: string;
  targetAmount: number;
}

export interface TargetAchievement {
  salespersonId: string;
  code: string;
  name: string;
  fiscalPeriodId: string;
  targetAmount: number;
  actualRevenue: number;
  variance: number;
  achievementPercentage: number;
}

export interface CommissionRule {
  id: string;
  salespersonId: string;
  minimumRevenue: number;
  commissionPercentage: number;
}

export interface CreateCommissionRuleRequest {
  minimumRevenue: number;
  commissionPercentage: number;
}
