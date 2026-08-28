export interface AccountReconciliationLine {
  accountId: string;
  accountCode: string;
  accountName: string;
  subledgerBalance: number;
  glBalance: number;
  difference: number;
}

export interface ArReconciliation {
  lines: AccountReconciliationLine[];
  totalSubledgerBalance: number;
  totalGlBalance: number;
  totalDifference: number;
}
