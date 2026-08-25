export interface Item {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  description: string | null;
  barcode: string | null;
  categoryId: string;
  categoryName: string;
  baseUomId: string;
  baseUomCode: string;
  lotTrackingRequired: boolean;
  expiryTrackingRequired: boolean;
  minQuantity: number | null;
  unitsPerCarton: number | null;
  isActive: boolean;
  createdAt: string;
}

export interface ItemCategory {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  isActive: boolean;
}

export interface UnitOfMeasure {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  isActive: boolean;
}

export interface CreateItemRequest {
  code: string;
  name: string;
  categoryId: string;
  baseUomId: string;
  arabicName: string | null;
  description: string | null;
  barcode: string | null;
  lotTrackingRequired: boolean;
  expiryTrackingRequired: boolean;
  minQuantity: number | null;
  unitsPerCarton: number | null;
}

export interface UpdateItemRequest {
  id: string;
  name: string;
  categoryId: string;
  baseUomId: string;
  arabicName: string | null;
  description: string | null;
  barcode: string | null;
  lotTrackingRequired: boolean;
  expiryTrackingRequired: boolean;
  minQuantity: number | null;
  unitsPerCarton: number | null;
}
