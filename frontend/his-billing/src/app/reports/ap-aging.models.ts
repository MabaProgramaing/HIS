import { AgingBuckets } from './ar-aging.models';

export interface SupplierAgingLine {
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  buckets: AgingBuckets;
}

export interface ApAgingReport {
  asOfDate: string;
  lines: SupplierAgingLine[];
  totals: AgingBuckets;
}
