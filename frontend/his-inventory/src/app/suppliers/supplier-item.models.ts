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

/**
 * The whole record, as `PUT /inventory/supplier-items/{id}` expects it -- every field is written,
 * so one omitted here is one cleared on the server.
 */
export interface UpdateSupplierItemRequest {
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

/**
 * The row as it stands, in the shape the update endpoint wants. A caller lays its own changes over
 * this so that what it does not show travels unchanged -- `purchaseUomId` and
 * `lastPriceEffectiveDate` in particular, which no screen edits and a partial payload would wipe.
 */
export function toUpdateSupplierItemRequest(row: SupplierItem): UpdateSupplierItemRequest {
  return {
    supplierPartNumber: row.supplierPartNumber,
    purchaseUomId: row.purchaseUomId,
    packSize: row.packSize,
    leadTimeDays: row.leadTimeDays,
    minimumOrderQuantity: row.minimumOrderQuantity,
    lastPrice: row.lastPrice,
    currency: row.currency,
    lastPriceEffectiveDate: row.lastPriceEffectiveDate,
    isApproved: row.isApproved,
    isPreferred: row.isPreferred,
  };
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
