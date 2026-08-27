export type ItemType =
  | 'Consumable'
  | 'Drug'
  | 'Reagent'
  | 'Implant'
  | 'DeviceAsset'
  | 'SparePart'
  | 'OfficeSupply'
  | 'Other';

export const ITEM_TYPES: ItemType[] = [
  'Consumable',
  'Drug',
  'Reagent',
  'Implant',
  'DeviceAsset',
  'SparePart',
  'OfficeSupply',
  'Other',
];

export type UnitConversionType = 'Purchase' | 'Issue' | 'Dispensing';

export const UNIT_CONVERSION_TYPES: UnitConversionType[] = ['Purchase', 'Issue', 'Dispensing'];

export interface ItemUnitConversion {
  id: string;
  itemId: string;
  fromUomId: string;
  fromUomCode: string;
  toUomId: string;
  toUomCode: string;
  factor: number;
  conversionType: UnitConversionType;
  effectiveDate: string;
  isActive: boolean;
}

export interface CreateItemUnitConversionRequest {
  fromUomId: string;
  toUomId: string;
  factor: number;
  conversionType: UnitConversionType;
  effectiveDate: string;
}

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
  type: ItemType;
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
  type: ItemType;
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
  type: ItemType;
  minQuantity: number | null;
  unitsPerCarton: number | null;
}
