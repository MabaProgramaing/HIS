export interface BankAccount {
  id: string;
  code: string;
  name: string;
  bankName: string;
  accountNumber: string;
  iban: string | null;
  swift: string | null;
  glAccountId: string;
  glAccountCode: string;
  glAccountName: string;
  isActive: boolean;
  /** The group company it belongs to; null in a single-company setup. */
  companyId: string | null;
}

export interface CreateBankAccountRequest {
  code: string;
  name: string;
  bankName: string;
  accountNumber: string;
  glAccountId: string;
  iban: string | null;
  swift: string | null;
}

export type BankTransactionType = 'Deposit' | 'Withdrawal' | 'TransferIn' | 'TransferOut';

export interface BankTransaction {
  id: string;
  number: string;
  bankAccountId: string;
  type: BankTransactionType;
  amount: number;
  transactionDate: string;
  description: string | null;
  counterpartyAccountId: string;
  counterpartyAccountCode: string;
  counterpartyAccountName: string;
  journalEntryId: string;
}

export interface RecordBankDepositRequest {
  bankAccountId: string;
  fiscalPeriodId: string;
  transactionDate: string;
  amount: number;
  offsetAccountId: string;
  description: string | null;
  referenceNumber: string | null;
}

export interface RecordBankWithdrawalRequest {
  bankAccountId: string;
  fiscalPeriodId: string;
  transactionDate: string;
  amount: number;
  offsetAccountId: string;
  description: string | null;
  referenceNumber: string | null;
}

export interface RecordBankTransferRequest {
  fromBankAccountId: string;
  toBankAccountId: string;
  fiscalPeriodId: string;
  transactionDate: string;
  amount: number;
  description: string | null;
  referenceNumber: string | null;
}
