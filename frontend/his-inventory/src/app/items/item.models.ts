export interface ItemTagSummary {
  id: string;
  name: string;
  arabicName: string | null;
}

export interface Item {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  description: string | null;
  barcode: string | null;
  categoryId: string;
  categoryName: string;
  categoryArabicName: string | null;
  baseUomId: string;
  baseUomCode: string;
  lotTrackingRequired: boolean;
  expiryTrackingRequired: boolean;
  serialTrackingRequired: boolean;
  manufacturerId: string | null;
  minQuantity: number | null;
  unitsPerCarton: number | null;
  isActive: boolean;
  createdAt: string;
  tags: ItemTagSummary[];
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

export interface ItemTag {
  id: string;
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
  serialTrackingRequired: boolean;
  manufacturerId: string | null;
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
  serialTrackingRequired: boolean;
  manufacturerId: string | null;
  minQuantity: number | null;
  unitsPerCarton: number | null;
}
