export interface PriceList {
  id: string;
  code: string;
  name: string;
  currencyId: string;
  currencyCode: string;
  isActive: boolean;
}

export interface CreatePriceListRequest {
  code: string;
  name: string;
  currencyId: string;
}

export interface PriceListLine {
  id: string;
  priceListId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  price: number;
  minimumQuantity: number;
  effectiveFrom: string;
  effectiveTo: string | null;
}

export interface AddPriceListLineRequest {
  itemId: string;
  price: number;
  minimumQuantity: number;
  effectiveFrom: string;
  effectiveTo: string | null;
}

export interface ResolvedItemPrice {
  itemId: string;
  quantity: number;
  asOfDate: string;
  price: number;
  priceListLineId: string;
}
