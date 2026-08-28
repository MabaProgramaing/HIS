export interface TrialBalanceLine {
  accountId: string;
  accountCode: string;
  accountName: string;
  accountType: string;
  normalBalance: 'Debit' | 'Credit';
  totalDebit: number;
  totalCredit: number;
  balance: number;
}

export interface TrialBalance {
  fiscalYearId: string;
  fiscalYearName: string;
  fiscalPeriodId: string;
  fiscalPeriodName: string;
  lines: TrialBalanceLine[];
  totalDebit: number;
  totalCredit: number;
}
