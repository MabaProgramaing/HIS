export interface AccountActivityLine {
  journalEntryId: string;
  journalEntryNumber: string;
  entryDate: string;
  description: string | null;
  status: string;
  debit: number;
  credit: number;
  /** The document that posted this line (spec §87) -- e.g. "SalesInvoice" -- or null for a hand-keyed entry. */
  sourceType: string | null;
  sourceId: string | null;
}

export interface AccountActivity {
  accountId: string;
  accountCode: string;
  accountName: string;
  from: string;
  to: string;
  lines: AccountActivityLine[];
  totalDebit: number;
  totalCredit: number;
}
