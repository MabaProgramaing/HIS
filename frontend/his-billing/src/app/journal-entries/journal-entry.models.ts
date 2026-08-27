export type JournalEntryStatus = 'Draft' | 'PendingApproval' | 'Approved' | 'Posted' | 'Reversed' | 'Cancelled';

export interface JournalEntrySummary {
  id: string;
  number: string;
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
  status: JournalEntryStatus;
  totalDebit: number;
  totalCredit: number;
}

export interface JournalEntryLine {
  id: string;
  accountId: string;
  accountCode: string;
  accountName: string;
  description: string | null;
  currencyCode: string;
  exchangeRate: number;
  debitAmount: number;
  creditAmount: number;
  baseCurrencyDebitAmount: number;
  baseCurrencyCreditAmount: number;
}

export interface JournalEntryDetail extends JournalEntrySummary {
  sourceType: string | null;
  sourceId: string | null;
  reversalOfJournalEntryId: string | null;
  reversedByJournalEntryId: string | null;
  postedAt: string | null;
  lines: JournalEntryLine[];
}

export interface CreateJournalEntryLineRequest {
  accountId: string;
  debitAmount: number;
  creditAmount: number;
  currencyCode: string;
  description: string | null;
}

export interface CreateJournalEntryRequest {
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
  lines: CreateJournalEntryLineRequest[];
}

export interface ReverseJournalEntryRequest {
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}
