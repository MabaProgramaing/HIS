import { AccountReconciliationLine } from './ar-reconciliation.models';

export interface ApReconciliation {
  lines: AccountReconciliationLine[];
  totalSubledgerBalance: number;
  totalGlBalance: number;
  totalDifference: number;
}
