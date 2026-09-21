/** What kind of sealed unit this is (spec §38, §14; HIS-079). */
export type MedicationKitKind = 'EmergencyCart' | 'CodeCart' | 'ProcedureKit' | 'AnesthesiaKit';

export type MedicationKitStatus = 'Sealed' | 'InUse' | 'Reconciled' | 'Retired';

export interface KitTemplateLine {
  id: string;
  medicationProductId: string;
  productCode: string;
  medicationGenericName: string;
  inventoryItemId: string;
  quantity: number;
  requiresWitness: boolean;
  isActive: boolean;
}

export interface KitTemplate {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  kind: MedicationKitKind;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  expiryWarningDays: number;
  requiresWitness: boolean;
  isActive: boolean;
  notes: string | null;
  lines: KitTemplateLine[];
}

/** One lot physically inside a kit, and what became of it when the kit was opened. */
export interface KitComponent {
  id: string;
  medicationProductId: string;
  productCode: string;
  medicationGenericName: string;
  inventoryItemId: string;
  quantity: number;
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  usedQuantity: number;
  returnedQuantity: number;
  remainingQuantity: number;
  requiresWitness: boolean;
}

/** One physical cart or kit on the board. */
export interface MedicationKit {
  id: string;
  kitTemplateId: string;
  templateCode: string;
  templateNameEn: string;
  kind: MedicationKitKind;
  code: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  wardId: string | null;
  wardNameEn: string | null;
  locationNote: string | null;
  status: MedicationKitStatus;
  sealNumber: string | null;
  sealedAt: string | null;
  sealedByName: string | null;
  cycleCount: number;
  earliestComponentExpiry: string | null;
  isExpiringSoon: boolean;
  expiryWarningDays: number;
  requiresWitness: boolean;
  sealBrokenAt: string | null;
  sealBrokenByName: string | null;
  patientId: string | null;
  patientName: string | null;
  procedureReference: string | null;
  useReason: string | null;
  reconciledAt: string | null;
  reconciledByName: string | null;
  reconciliationWitnessName: string | null;
  components: KitComponent[];
}

export interface AssembleKitRequest {
  kitTemplateId: string;
  code: string;
  sealNumber: string;
  kitInstanceId?: string | null;
  wardId?: string | null;
  locationNote?: string | null;
}

export interface BreakSealRequest {
  patientId?: string | null;
  encounterId?: string | null;
  procedureReference?: string | null;
  reason?: string | null;
}

export interface ReconcileKitRequest {
  components: { componentId: string; usedQuantity: number; returnedQuantity: number }[];
  witnessUserId?: string | null;
  notes?: string | null;
}
