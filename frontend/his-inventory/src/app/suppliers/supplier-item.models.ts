export interface SupplierItem {
  id: string;
  supplierId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  supplierPartNumber: string | null;
  purchaseUomId: string | null;
  packSize: number | null;
  leadTimeDays: number | null;
  minimumOrderQuantity: number | null;
  lastPrice: number | null;
  currency: string | null;
  lastPriceEffectiveDate: string | null;
  isApproved: boolean;
  isPreferred: boolean;
}

export interface CreateSupplierItemRequest {
  supplierId: string;
  itemId: string;
  supplierPartNumber: string | null;
  packSize: number | null;
  leadTimeDays: number | null;
  minimumOrderQuantity: number | null;
  lastPrice: number | null;
  currency: string | null;
  isApproved: boolean;
  isPreferred: boolean;
}
