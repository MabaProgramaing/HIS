export type ProcedureTemplateVersionStatus = 'Draft' | 'Published' | 'Superseded';

export type SubstitutePolicy = 'None' | 'SameCategory' | 'RequiresApproval';

export interface ProcedureBomLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  standardQuantity: number;
  uomId: string;
  uomCode: string;
  isMandatory: boolean;
  substitutePolicy: SubstitutePolicy;
  minimumQuantity: number | null;
  maximumQuantity: number | null;
  logicalKitId: string | null;
  logicalKitName: string | null;
  note: string | null;
}

export interface ProcedureTemplateVersion {
  id: string;
  versionNumber: number;
  effectiveDate: string;
  status: ProcedureTemplateVersionStatus;
  publishedAt: string | null;
  changeSummary: string | null;
  lines: ProcedureBomLine[];
}

export interface ProcedureTemplate {
  id: string;
  procedureCode: string;
  name: string;
  arabicName: string | null;
  departmentWarehouseId: string | null;
  departmentWarehouseName: string | null;
  facilityId: string | null;
  isActive: boolean;
  notes: string | null;
  currentVersionNumber: number | null;
  versions: ProcedureTemplateVersion[];
}

export interface ProcedureTemplateSummary {
  id: string;
  procedureCode: string;
  name: string;
  arabicName: string | null;
  departmentWarehouseName: string | null;
  isActive: boolean;
  currentVersionNumber: number | null;
  versionCount: number;
}

/** Kit components appear as their own rows — that is what "exploded" means. */
export interface ProcedureDemandLine {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  requiredQuantity: number;
  isMandatory: boolean;
  fromKitId: string | null;
  fromKitName: string | null;
  /** Everything on the shelf, usable or not. */
  availableQuantity: number;
  /** What picking would actually release once expiry, recall and quarantine rules apply. */
  eligibleQuantity: number;
  shortageQuantity: number;
  suggestedLotNumber: string | null;
  suggestedExpiryDate: string | null;
}

export interface ProcedureDemand {
  procedureTemplateId: string;
  procedureCode: string;
  templateName: string;
  templateVersionNumber: number;
  versionEffectiveDate: string;
  warehouseId: string;
  warehouseName: string;
  lineCount: number;
  shortageCount: number;
  hasMandatoryShortage: boolean;
  lines: ProcedureDemandLine[];
}

export interface KitComponent {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  quantity: number;
  uomId: string;
  uomCode: string;
  isMandatory: boolean;
  note: string | null;
}

export interface LogicalKit {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  isActive: boolean;
  notes: string | null;
  components: KitComponent[];
}

export interface CreateProcedureTemplateRequest {
  procedureCode: string;
  name: string;
  arabicName: string | null;
  departmentWarehouseId: string | null;
  facilityId: string | null;
  notes: string | null;
}

export interface AddVersionRequest {
  effectiveDate: string;
  changeSummary: string | null;
}

export interface AddBomLineRequest {
  itemId: string;
  standardQuantity: number;
  uomId: string;
  isMandatory: boolean;
  substitutePolicy: SubstitutePolicy;
  minimumQuantity: number | null;
  maximumQuantity: number | null;
  logicalKitId: string | null;
  note: string | null;
}

export interface ReserveProcedureMaterialsRequest {
  warehouseId: string;
  templateVersionNumber: number | null;
  procedureReferenceId: string | null;
  expiresAt: string | null;
  multiplier: number;
  mandatoryOnly: boolean;
}

export interface CreateLogicalKitRequest {
  code: string;
  name: string;
  arabicName: string | null;
  notes: string | null;
}

export interface AddKitComponentRequest {
  itemId: string;
  quantity: number;
  uomId: string;
  isMandatory: boolean;
  note: string | null;
}

export const SUBSTITUTE_POLICIES: readonly SubstitutePolicy[] = ['None', 'SameCategory', 'RequiresApproval'];
