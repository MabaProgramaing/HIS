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
  unitsPerPackage: number;
  packageUnitOfMeasureId: string | null;
  packageUnitName: string | null;
  dispensingUnitOfMeasureId: string | null;
  dispensingUnitName: string | null;
  barcode: string | null;
  globalTradeItemNumber: string | null;
  manufacturerProductCode: string | null;
  isPreferred: boolean;
  substitutionGroupCode: string | null;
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
  barcode: string | null;
  globalTradeItemNumber: string | null;
  manufacturerProductCode: string | null;
  isPreferred: boolean;
  substitutionGroupCode: string | null;
  marketAuthorizationNumber: string | null;
  marketAuthorizationExpiry: string | null;
}

/** The Inventory item a product is dispensed from -- read from the Inventory module, never mastered here. */
export interface InventoryItemOption {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
}
