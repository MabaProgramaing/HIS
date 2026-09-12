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
  gtin: string | null;
  udiDeviceIdentifier: string | null;
  udiIssuingAgency: UdiIssuingAgency | null;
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
  gtin: string | null;
  udiDeviceIdentifier: string | null;
  udiIssuingAgency: UdiIssuingAgency | null;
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
  gtin: string | null;
  udiDeviceIdentifier: string | null;
  udiIssuingAgency: UdiIssuingAgency | null;
  lotTrackingRequired: boolean;
  expiryTrackingRequired: boolean;
  serialTrackingRequired: boolean;
  manufacturerId: string | null;
  type: ItemType;
  minQuantity: number | null;
  unitsPerCarton: number | null;
}

/**
 * Who issued a device's UDI. The identifier is only decodable against its agency, so the two are
 * always captured together — see the backend `UdiIssuingAgency`.
 */
export type UdiIssuingAgency = 'Gs1' | 'Hibcc' | 'Iccbba' | 'Ifa';

export const UDI_ISSUING_AGENCIES: UdiIssuingAgency[] = ['Gs1', 'Hibcc', 'Iccbba', 'Ifa'];

/** Item types for which a UDI is a regulatory requirement rather than a convenience. */
export const UDI_REQUIRED_ITEM_TYPES: ItemType[] = ['Implant', 'DeviceAsset'];

/** One batch of an item on hand — the lot half of a UDI's production identifier. */
export interface StockLot {
  id: string;
  itemId: string;
  itemCode: string;
  lotNumber: string;
  expiryDate: string | null;
  manufacturingDate: string | null;
  manufacturerId: string | null;
  countryOfOrigin: string | null;
  supplierId: string | null;
  isRecallBlocked: boolean;
  quantityOnHand: number;
}

/** One serialised unit of an item — the serial half of a UDI's production identifier. */
export interface StockSerial {
  id: string;
  itemId: string;
  serialNumber: string;
  stockLotId: string | null;
  status: string;
  currentWarehouseId: string | null;
  currentLocationId: string | null;
}
