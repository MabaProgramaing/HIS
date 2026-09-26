export type AntimicrobialRestrictionLevel =
  | 'NotAntimicrobial'
  | 'Unrestricted'
  | 'Monitored'
  | 'Restricted'
  | 'ApprovalRequired';

export type FormularyStatus = 'Formulary' | 'Restricted' | 'NonFormulary' | 'TemporarilyUnavailable' | 'Retired';

/** How lots of a medication are suggested at dispense (spec §10; HIS-073). */
export type MedicationLotSelectionRule = 'Fefo' | 'Fifo' | 'SpecificLotRequired';

/** Autocomplete row -- deliberately small; the safety flags are the part a pharmacist must see while picking. */
export interface MedicationConceptLookup {
  id: string;
  code: string;
  genericNameEn: string;
  genericNameAr: string | null;
  strengthDisplay: string | null;
  doseForm: string;
  isControlled: boolean;
  isHighAlert: boolean;
  isHazardous: boolean;
  lasaGroupItemId: string | null;
  formularyStatus: FormularyStatus | null;
  requiresFormularyApproval: boolean;
}

export interface MedicationConceptIngredient {
  ingredientItemId: string;
  ingredientName: string;
  strengthValue: number | null;
  strengthUnitItemId: string | null;
  strengthUnitName: string | null;
  isActiveIngredient: boolean;
}

export interface MedicationSynonym {
  term: string;
  languageCode: string | null;
  isPreferred: boolean;
}

export interface MedicationConcept {
  id: string;
  code: string;
  genericNameEn: string;
  genericNameAr: string | null;
  strengthDisplay: string | null;
  doseFormItemId: string;
  doseFormName: string;
  defaultRouteItemId: string;
  defaultRouteName: string;
  therapeuticClassItemId: string | null;
  therapeuticClassName: string | null;
  therapeuticSubclassItemId: string | null;
  defaultDoseUnitItemId: string | null;
  defaultDoseUnitName: string | null;
  dispensingUnitOfMeasureId: string | null;
  dispensingUnitName: string | null;
  isControlled: boolean;
  controlledCategoryItemId: string | null;
  controlledCategoryName: string | null;
  isHighAlert: boolean;
  lasaGroupItemId: string | null;
  lasaGroupName: string | null;
  antimicrobialLevel: AntimicrobialRestrictionLevel;
  isHazardous: boolean;
  requiresRefrigeration: boolean;
  storageConditionItemId: string | null;
  storageConditionName: string | null;
  isPediatricApplicable: boolean;
  isNeonatalApplicable: boolean;
  pregnancyCategoryItemId: string | null;
  pregnancyCategoryName: string | null;
  requiresRenalAdjustment: boolean;
  requiresHepaticAdjustment: boolean;
  dosingNotes: string | null;
  medicationDefinitionId: string | null;
  standardCode: string | null;
  codingSystem: string | null;
  effectiveFrom: string | null;
  effectiveTo: string | null;
  isActive: boolean;
  ingredients: MedicationConceptIngredient[];
  routeItemIds: string[];
  synonyms: MedicationSynonym[];
  lotSelectionRule: MedicationLotSelectionRule;
  productCount: number;
}

export interface MedicationIngredientInput {
  ingredientItemId: string;
  strengthValue: number | null;
  strengthUnitItemId: string | null;
  isActiveIngredient: boolean;
}

export interface MedicationSynonymInput {
  term: string;
  languageCode: string | null;
  isPreferred: boolean;
}

export interface SaveMedicationConceptRequest {
  code: string;
  genericNameEn: string;
  genericNameAr: string | null;
  strengthDisplay: string | null;
  doseFormItemId: string;
  defaultRouteItemId: string;
  therapeuticClassItemId: string | null;
  therapeuticSubclassItemId: string | null;
  defaultDoseUnitItemId: string | null;
  dispensingUnitOfMeasureId: string | null;
  isControlled: boolean;
  controlledCategoryItemId: string | null;
  isHighAlert: boolean;
  lasaGroupItemId: string | null;
  antimicrobialLevel: AntimicrobialRestrictionLevel;
  isHazardous: boolean;
  requiresRefrigeration: boolean;
  storageConditionItemId: string | null;
  isPediatricApplicable: boolean;
  isNeonatalApplicable: boolean;
  pregnancyCategoryItemId: string | null;
  requiresRenalAdjustment: boolean;
  requiresHepaticAdjustment: boolean;
  dosingNotes: string | null;
  medicationDefinitionId: string | null;
  standardCode: string | null;
  codingSystem: string | null;
  effectiveFrom: string | null;
  effectiveTo: string | null;
  ingredients: MedicationIngredientInput[];
  routeItemIds: string[];
  synonyms: MedicationSynonymInput[];
  lotSelectionRule?: MedicationLotSelectionRule | null;
}
