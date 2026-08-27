export interface AgingBuckets {
  current: number;
  days1To30: number;
  days31To60: number;
  days61To90: number;
  over90: number;
  total: number;
}

export interface CustomerAgingLine {
  customerId: string;
  customerCode: string;
  customerName: string;
  buckets: AgingBuckets;
}

export interface ArAgingReport {
  asOfDate: string;
  lines: CustomerAgingLine[];
  totals: AgingBuckets;
}
