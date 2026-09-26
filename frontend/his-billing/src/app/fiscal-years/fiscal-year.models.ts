export type FiscalYearStatus = 'Open' | 'Closed' | 'Locked';
export type FiscalPeriodStatus = 'Open' | 'SoftClosed' | 'Closed' | 'Locked';

export interface FiscalYear {
  id: string;
  code: string;
  name: string;
  startDate: string;
  endDate: string;
  status: FiscalYearStatus;
}

export interface FiscalPeriod {
  id: string;
  fiscalYearId: string;
  name: string;
  startDate: string;
  endDate: string;
  status: FiscalPeriodStatus;
}

export interface CreateFiscalYearRequest {
  code: string;
  name: string;
  startDate: string;
  endDate: string;
}

export interface CreateFiscalPeriodRequest {
  name: string;
  startDate: string;
  endDate: string;
}

export interface CloseFiscalYearRequest {
  retainedEarningsAccountId: string;
  closingEntryDate: string;
}
