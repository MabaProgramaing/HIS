import { AccountReconciliationLine } from './ar-reconciliation.models';

export interface TaxReconciliation {
  lines: AccountReconciliationLine[];
  totalSubledgerBalance: number;
  totalGlBalance: number;
  totalDifference: number;
}
