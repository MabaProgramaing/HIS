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
 * The item as the update endpoint wants it, built from the item as last read.
 *
 * `PUT /inventory/items/{id}` takes the whole item, so editing one part of it still has to send
 * every field. This is the starting point a section's own values are laid over (see
 * `withSectionChanges`), which is what makes section-at-a-time editing possible without a new
 * endpoint -- and what stops a section save blanking a field it does not render.
 *
 * `isActive` is deliberately absent: it has its own endpoint (`PUT /items/{id}/active`) and is not
 * part of this body.
 */
export function toUpdateItemRequest(item: Item): UpdateItemRequest {
  return {
    id: item.id,
    name: item.name,
    categoryId: item.categoryId,
    baseUomId: item.baseUomId,
    arabicName: item.arabicName,
    description: item.description,
    barcode: item.barcode,
    gtin: item.gtin,
    udiDeviceIdentifier: item.udiDeviceIdentifier,
    udiIssuingAgency: item.udiIssuingAgency,
    lotTrackingRequired: item.lotTrackingRequired,
    expiryTrackingRequired: item.expiryTrackingRequired,
    serialTrackingRequired: item.serialTrackingRequired,
    manufacturerId: item.manufacturerId,
    type: item.type,
    minQuantity: item.minQuantity,
    unitsPerCarton: item.unitsPerCarton,
  };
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

// ---- Item 360 (HIS-064) --------------------------------------------------------------------

export type StockStatusCode = 'Available' | 'Quarantine' | 'Reserved' | 'Damaged' | 'Expired' | string;

export type StockCoverStatus = 'Unknown' | 'Covered' | 'Tight' | 'Short';

export interface Item360Balance {
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  locationId: string | null;
  locationCode: string | null;
  stockStatus: StockStatusCode;
  quantityOnHand: number;
}

export interface Item360Lot {
  lotId: string;
  lotNumber: string;
  expiryDate: string | null;
  daysUntilExpiry: number | null;
  isRecallBlocked: boolean;
  quantityOnHand: number;
  warehouseCount: number;
}

export interface Item360Movement {
  id: string;
  type: string;
  isInbound: boolean;
  warehouseId: string;
  warehouseCode: string;
  quantity: number;
  lotNumber: string | null;
  referenceNumber: string | null;
  reasonCode: string | null;
  unitCost: number | null;
  occurredAt: string;
}

export interface Item360Supplier {
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  isPreferred: boolean;
  isApproved: boolean;
  leadTimeDays: number | null;
  lastPrice: number | null;
  currency: string | null;
  lastPriceEffectiveDate: string | null;
  lastReceiptUnitCost: number | null;
  lastReceiptAt: string | null;
}

export interface Item360Cover {
  warehouseId: string;
  warehouseCode: string;
  onHand: number;
  averageDailyConsumption: number;
  coverDays: number | null;
  supplierLeadTimeDays: number | null;
  status: StockCoverStatus;
  reorderPoint: number | null;
  parQuantity: number | null;
  safetyStock: number | null;
}

export interface Item360Document {
  kind: 'purchase-order' | 'asn' | string;
  id: string;
  number: string;
  status: string;
  warehouseId: string;
  warehouseCode: string;
  quantity: number;
  outstanding: number;
  expectedDate: string | null;
  route: string;
}

export interface Item360Recall {
  id: string;
  number: string;
  classification: string;
  status: string;
  reason: string;
  announcedAt: string;
  blockedLotCount: number;
}

export interface Item360Summary {
  totalOnHand: number;
  availableOnHand: number;
  quarantinedOnHand: number;
  warehouseCount: number;
  lotCount: number;
  expiringSoonLotCount: number;
  openRecallCount: number;
  openDocumentCount: number;
  lastMovementAt: string | null;
}

export interface Item360 {
  item: Item;
  summary: Item360Summary;
  balances: Item360Balance[];
  lots: Item360Lot[];
  movements: Item360Movement[];
  suppliers: Item360Supplier[];
  cover: Item360Cover[];
  openDocuments: Item360Document[];
  recalls: Item360Recall[];
  eTag: string;
  generatedAt: string;
}
