export interface PettyCashFund {
  id: string;
  code: string;
  name: string;
  custodianName: string;
  fundAccountId: string;
  fundAccountCode: string;
  fundAccountName: string;
  imprestAmount: number;
  isActive: boolean;
  /** The group company it belongs to; null in a single-company setup. */
  companyId: string | null;
}

export interface CreatePettyCashFundRequest {
  code: string;
  name: string;
  custodianName: string;
  fundAccountId: string;
  imprestAmount: number;
}

export type PettyCashTransactionType = 'Funding' | 'Expense' | 'Replenishment' | 'Settlement';

export interface PettyCashTransaction {
  id: string;
  number: string;
  fundId: string;
  type: PettyCashTransactionType;
  amount: number;
  transactionDate: string;
  description: string | null;
  expenseAccountId: string | null;
  expenseAccountCode: string | null;
  expenseAccountName: string | null;
  counterpartyAccountId: string | null;
  counterpartyAccountCode: string | null;
  counterpartyAccountName: string | null;
  journalEntryId: string | null;
  replenishmentTransactionId: string | null;
  isOutstanding: boolean;
}

export interface FundPettyCashRequest {
  fundId: string;
  fiscalPeriodId: string;
  transactionDate: string;
  amount: number;
  sourceAccountId: string;
  description: string | null;
}

export interface RecordPettyCashExpenseRequest {
  fundId: string;
  transactionDate: string;
  amount: number;
  expenseAccountId: string;
  description: string | null;
}

export interface ReplenishPettyCashFundRequest {
  fundId: string;
  fiscalPeriodId: string;
  transactionDate: string;
  sourceAccountId: string;
  description: string | null;
}

export interface SettlePettyCashFundRequest {
  fundId: string;
  fiscalPeriodId: string;
  settlementDate: string;
  destinationAccountId: string;
  description: string | null;
}
