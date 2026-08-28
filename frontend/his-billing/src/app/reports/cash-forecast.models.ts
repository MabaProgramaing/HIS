export interface BankAccountPosition {
  bankAccountId: string;
  code: string;
  name: string;
  bookBalance: number;
}

export interface CashForecastBuckets {
  overdue: number;
  due0To30: number;
  due31To60: number;
  due61To90: number;
  dueOver90: number;
  total: number;
}

export interface ProjectedCashPosition {
  after30Days: number;
  after60Days: number;
  after90Days: number;
}

export interface CashForecast {
  asOfDate: string;
  currentCashPosition: number;
  bankPositions: BankAccountPosition[];
  scheduledReceipts: CashForecastBuckets;
  scheduledPayments: CashForecastBuckets;
  netCashFlow: CashForecastBuckets;
  projected: ProjectedCashPosition;
}
