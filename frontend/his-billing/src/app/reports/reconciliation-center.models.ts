import { AccountReconciliationLine, ArReconciliation } from './ar-reconciliation.models';

export type ApReconciliation = ArReconciliation;
export type TaxReconciliation = ArReconciliation;
export type FixedAssetReconciliation = ArReconciliation;

export interface BankAccountUnreconciled {
  bankAccountId: string;
  bankAccountCode: string;
  bankAccountName: string;
  unmatchedTransactionCount: number;
  unmatchedAmount: number;
}

export interface BankUnreconciledSummary {
  accounts: BankAccountUnreconciled[];
  totalUnmatchedTransactionCount: number;
  totalUnmatchedAmount: number;
}

export interface ReconciliationCenter {
  ar: ArReconciliation;
  ap: ApReconciliation;
  tax: TaxReconciliation;
  fixedAsset: FixedAssetReconciliation;
  bank: BankUnreconciledSummary | null;
}

export type { AccountReconciliationLine };
