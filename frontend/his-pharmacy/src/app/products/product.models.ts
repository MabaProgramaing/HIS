export interface MedicationProduct {
  id: string;
  medicationConceptId: string;
  medicationCode: string;
  medicationGenericName: string;
  medicationStrength: string | null;
  code: string;
  brandNameEn: string;
  brandNameAr: string | null;
  manufacturerId: string | null;
  manufacturerName: string | null;
  inventoryItemId: string;
  inventoryItemCode: string;
  inventoryItemName: string;
  inventoryLotTracked: boolean;
  inventoryExpiryTracked: boolean;
  /** The unit the Inventory ledger counts this item in; every pharmacy quantity converts to it (HIS-071). */
  stockUnitOfMeasureId: string;
  stockUnitName: string;
  unitsPerPackage: number;
  packageUnitOfMeasureId: string | null;
  packageUnitName: string | null;
  dispensingUnitOfMeasureId: string | null;
  dispensingUnitName: string | null;
  administrationUnitOfMeasureId: string | null;
  administrationUnitName: string | null;
  administrationUnitsPerDispensingUnit: number | null;
  barcode: string | null;
  globalTradeItemNumber: string | null;
  manufacturerProductCode: string | null;
  /** Enterprise default for the medication; a facility in `preferredFacilityIds` overrides it locally. */
  isPreferred: boolean;
  preferredFacilityIds: string[];
  substitutionGroupId: string | null;
  substitutionGroupCode: string | null;
  substitutionGroupNameEn: string | null;
  substitutionGroupNameAr: string | null;
  marketAuthorizationNumber: string | null;
  marketAuthorizationExpiry: string | null;
  isActive: boolean;
}

export interface SaveMedicationProductRequest {
  medicationConceptId: string;
  code: string;
  brandNameEn: string;
  brandNameAr: string | null;
  inventoryItemId: string;
  unitsPerPackage: number;
  manufacturerId: string | null;
  packageUnitOfMeasureId: string | null;
  dispensingUnitOfMeasureId: string | null;
  administrationUnitOfMeasureId: string | null;
  administrationUnitsPerDispensingUnit: number | null;
  barcode: string | null;
  globalTradeItemNumber: string | null;
  manufacturerProductCode: string | null;
  isPreferred: boolean;
  preferredFacilityIds: string[];
  substitutionGroupId: string | null;
  marketAuthorizationNumber: string | null;
  marketAuthorizationExpiry: string | null;
}

/** Reference data: products in one group are interchangeable without a therapeutic decision (spec §5.2, §40). */
export interface MedicationSubstitutionGroup {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  isActive: boolean;
  productCount: number;
}

export interface SaveMedicationSubstitutionGroupRequest {
  code: string;
  nameEn: string;
  nameAr: string | null;
  isActive: boolean;
}

/** 1 `fromUomId` = `factor` × `toUomId`; `source` says whether Inventory or the product defined it. */
export interface UnitConversionEdge {
  fromUomId: string;
  toUomId: string;
  factor: number;
  source: 'Inventory' | 'Product';
}

export interface MedicationProductUnits {
  medicationProductId: string;
  stockUnitOfMeasureId: string;
  packageUnitOfMeasureId: string | null;
  dispensingUnitOfMeasureId: string | null;
  administrationUnitOfMeasureId: string | null;
  conversions: UnitConversionEdge[];
}

export interface MedicationQuantityConversion {
  medicationProductId: string;
  quantity: number;
  fromUnitOfMeasureId: string;
  toUnitOfMeasureId: string;
  convertedQuantity: number;
  stockQuantity: number;
  stockUnitOfMeasureId: string;
}

/** The Inventory item a product is dispensed from -- read from the Inventory module, never mastered here. */
export interface InventoryItemOption {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
}
