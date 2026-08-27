export interface Salesperson {
  id: string;
  code: string;
  name: string;
  email: string | null;
  commissionPercentage: number;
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
