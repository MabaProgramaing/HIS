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
  /** Also expressed in this currency (spec §44 Reporting Currency) when the filtered company has one configured. */
  reportingCurrencyCode: string | null;
  totalDebitReportingCurrency: number | null;
  totalCreditReportingCurrency: number | null;
}
