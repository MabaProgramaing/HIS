export type BankReconciliationStatus = 'InProgress' | 'Completed';

export interface BankReconciliationSummary {
  id: string;
  bankAccountId: string;
  statementDate: string;
  statementEndingBalance: number;
  status: BankReconciliationStatus;
}

export interface MatchedBankTransaction {
  bankTransactionId: string;
  number: string;
  type: string;
  amount: number;
}

export interface BankStatementLine {
  id: string;
  transactionDate: string;
  description: string | null;
  amount: number;
  referenceNumber: string | null;
  matches: MatchedBankTransaction[];
}

export interface UnmatchedBankTransaction {
  id: string;
  number: string;
  type: string;
  amount: number;
  transactionDate: string;
  description: string | null;
}

export interface BankReconciliation {
  id: string;
  bankAccountId: string;
  bankAccountCode: string;
  bankAccountName: string;
  statementDate: string;
  statementEndingBalance: number;
  status: BankReconciliationStatus;
  statementLines: BankStatementLine[];
  unmatchedTransactions: UnmatchedBankTransaction[];
  bookBalance: number;
  adjustedBankBalance: number;
  difference: number;
}

export interface CreateBankReconciliationRequest {
  bankAccountId: string;
  statementDate: string;
  statementEndingBalance: number;
}

export interface AddBankStatementLineRequest {
  transactionDate: string;
  description: string | null;
  amount: number;
  referenceNumber: string | null;
}
