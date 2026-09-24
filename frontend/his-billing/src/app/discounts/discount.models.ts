export type InvoiceDiscountType = 'Percentage' | 'FixedAmount';
export type DiscountDirection = 'Sales' | 'Purchase';
export type DiscountStage = 'Line' | 'Item' | 'Invoice';
export type DiscountTaxBase = 'AfterDiscount' | 'BeforeDiscount';
export type DiscountApplication = 'Automatic' | 'OnRequest';
export type DiscountKind =
  | 'Customer'
  | 'CustomerGroup'
  | 'Supplier'
  | 'Item'
  | 'Quantity'
  | 'Volume'
  | 'Wholesale'
  | 'Seasonal'
  | 'Promotion'
  | 'Coupon'
  | 'Contract';

export interface DiscountRule {
  id: string;
  sortOrder: number;
  stage: DiscountStage;
  valueType: InvoiceDiscountType;
  value: number;
  itemId: string | null;
  itemCode: string | null;
  itemCategoryId: string | null;
  itemCategoryCode: string | null;
  minimumQuantity: number;
  minimumAmount: number;
}

export interface DiscountRuleSet {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  kind: DiscountKind;
  direction: DiscountDirection;
  application: DiscountApplication;
  effectiveFrom: string;
  effectiveTo: string | null;
  customerId: string | null;
  customerCode: string | null;
  customerGroupId: string | null;
  customerGroupCode: string | null;
  supplierId: string | null;
  supplierCode: string | null;
  contractId: string | null;
  contractCode: string | null;
  isActive: boolean;
  rules: DiscountRule[];
}

export interface DiscountRuleSetQuery {
  includeInactive?: boolean;
  direction?: DiscountDirection;
  search?: string;
  /** With a party, narrows to the sets that could discount that invoice -- what an invoice picker offers. */
  applicableOn?: string;
  customerId?: string;
  supplierId?: string;
  contractId?: string;
}

export interface CreateDiscountRuleSetRequest {
  code: string;
  nameEn: string;
  nameAr: string | null;
  kind: DiscountKind;
  direction: DiscountDirection;
  application: DiscountApplication;
  effectiveFrom: string;
  effectiveTo: string | null;
  customerId: string | null;
  customerGroupId: string | null;
  supplierId: string | null;
  contractId: string | null;
}

export interface AddDiscountRuleRequest {
  stage: DiscountStage;
  valueType: InvoiceDiscountType;
  value: number;
  itemId: string | null;
  itemCategoryId: string | null;
  minimumQuantity: number;
  minimumAmount: number;
}

export interface DiscountCalculationPolicy {
  direction: DiscountDirection;
  firstStage: DiscountStage;
  secondStage: DiscountStage;
  thirdStage: DiscountStage;
  taxBase: DiscountTaxBase;
  /** False when nothing has been saved and the spec §43 default (Line, Item, Invoice; tax after discount) applies. */
  isConfigured: boolean;
}

export interface SetDiscountCalculationPolicyRequest {
  firstStage: DiscountStage;
  secondStage: DiscountStage;
  thirdStage: DiscountStage;
  taxBase: DiscountTaxBase;
}

/** Where an invoice line's discount came from, stage by stage; a null source with an amount is a manual discount. */
export interface InvoiceLineDiscount {
  discountRuleSetId: string | null;
  discountRuleSetCode: string | null;
  lineDiscountAmount: number;
  lineDiscountSource: string | null;
  itemDiscountAmount: number;
  itemDiscountSource: string | null;
  invoiceDiscountAmount: number;
  invoiceDiscountSource: string | null;
  taxableAmount: number;
}

export interface CodeLookup {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}
