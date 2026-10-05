import { ClinicalNoteType } from '../clinical-notes/clinical-note.models';

export interface ClinicalNoteTemplate {
  id: string;
  name: string;
  noteType: ClinicalNoteType;
  specialty: string | null;
  department: string | null;
  requiresCosignature: boolean;
  isActive: boolean;
}

/**
 * v1 dynamic form renderer supports only the simple scalar field types (spec §24's full control
 * list also has CodedConcept/DiagnosisSearch/BodyLocation/Medication/LaboratoryObservation/
 * RepeatingSection/CalculatedValue/Signature -- those are NOT implemented; a template using them
 * falls back to the raw StructuredDataJson textarea rather than faking a renderer for them).
 */
export type SupportedFieldType = 'Text' | 'Numeric' | 'Date' | 'Time' | 'Dropdown' | 'Checkbox' | 'Radio';

export interface ClinicalNoteFieldDefinition {
  id: string;
  label: string;
  type: string;
  required: boolean;
  options?: string[] | null;
}

export interface ClinicalNoteTemplateVersion {
  id: string;
  clinicalNoteTemplateId: string;
  versionNumber: number;
  fieldDefinitionsJson: string;
  publishedAt: string;
  isActive: boolean;
}

export interface CreateClinicalNoteTemplateRequest {
  name: string;
  noteType: ClinicalNoteType;
  requiresCosignature: boolean;
  specialty: string | null;
  department: string | null;
  specialtyItemId?: string | null;
  departmentItemId?: string | null;
}

export const SUPPORTED_FIELD_TYPES: SupportedFieldType[] = ['Text', 'Numeric', 'Date', 'Time', 'Dropdown', 'Checkbox', 'Radio'];
