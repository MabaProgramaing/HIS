export type ExchangeRateSource = 'Manual' | 'Api';

export interface ExchangeRate {
  id: string;
  currencyCode: string;
  rate: number;
  effectiveDate: string;
  source: ExchangeRateSource;
}

export interface CreateExchangeRateRequest {
  currencyCode: string;
  rate: number;
  effectiveDate: string;
  source: ExchangeRateSource;
}
