export type ChequeDirection = 'Incoming' | 'Outgoing';

export type ChequeStatus = 'Recorded' | 'Deposited' | 'Cleared' | 'Bounced' | 'Cancelled';

export interface Cheque {
  id: string;
  number: string;
  chequeNumber: string;
  direction: ChequeDirection;
  bankAccountId: string;
  bankAccountCode: string;
  bankAccountName: string;
  counterpartyName: string;
  amount: number;
  issueDate: string;
  dueDate: string | null;
  offsetAccountId: string;
  offsetAccountCode: string;
  offsetAccountName: string;
  description: string | null;
  status: ChequeStatus;
  journalEntryId: string | null;
  reversalJournalEntryId: string | null;
}

export interface IssueOutgoingChequeRequest {
  chequeNumber: string;
  bankAccountId: string;
  payeeName: string;
  amount: number;
  issueDate: string;
  dueDate: string | null;
  fiscalPeriodId: string;
  offsetAccountId: string;
  description: string | null;
}

export interface RecordIncomingChequeRequest {
  chequeNumber: string;
  bankAccountId: string;
  payerName: string;
  amount: number;
  receivedDate: string;
  dueDate: string | null;
  offsetAccountId: string;
  description: string | null;
}

export interface DepositIncomingChequeRequest {
  fiscalPeriodId: string;
  depositDate: string;
}

export interface BounceChequeRequest {
  fiscalPeriodId: string;
  bounceDate: string;
  description: string | null;
}

export interface CancelChequeRequest {
  fiscalPeriodId: string | null;
  cancelDate: string | null;
  description: string | null;
}
