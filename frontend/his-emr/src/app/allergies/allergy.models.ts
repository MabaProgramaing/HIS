export type AllergyCategory = 'Medication' | 'Food' | 'Environmental' | 'Contrast' | 'Other';
export type AllergySeverity = 'Mild' | 'Moderate' | 'Severe' | 'LifeThreatening';
export type AllergyCriticality = 'Low' | 'UnableToAssess' | 'High';
export type AllergyVerificationStatus = 'Unconfirmed' | 'Confirmed' | 'Refuted' | 'EnteredInError';
export type AllergyStatus = 'Active' | 'Inactive' | 'Resolved';

export interface Allergy {
  id: string;
  patientId: string;
  category: AllergyCategory;
  allergen: string;
  reactionDescription: string;
  severity: AllergySeverity;
  criticality: AllergyCriticality;
  verificationStatus: AllergyVerificationStatus;
  status: AllergyStatus;
  onsetDate: string | null;
  notes: string | null;
  recordedBy: string;
  recordedAt: string;
}

export interface RecordAllergyRequest {
  patientId: string;
  category: AllergyCategory;
  allergen: string | null;
  reactionDescription: string | null;
  severity: AllergySeverity;
  criticality: AllergyCriticality;
  verificationStatus: AllergyVerificationStatus;
  onsetDate: string | null;
  notes: string | null;
  allergenItemId?: string | null;
  reactionItemId?: string | null;
}

export interface UpdateAllergyClinicalDetailsRequest {
  reactionDescription: string;
  severity: AllergySeverity;
  criticality: AllergyCriticality;
  verificationStatus: AllergyVerificationStatus;
  notes: string | null;
}

export const ALLERGY_CATEGORY_OPTIONS: AllergyCategory[] = ['Medication', 'Food', 'Environmental', 'Contrast', 'Other'];
export const ALLERGY_SEVERITY_OPTIONS: AllergySeverity[] = ['Mild', 'Moderate', 'Severe', 'LifeThreatening'];
export const ALLERGY_CRITICALITY_OPTIONS: AllergyCriticality[] = ['Low', 'UnableToAssess', 'High'];
export const ALLERGY_VERIFICATION_STATUS_OPTIONS: AllergyVerificationStatus[] = ['Unconfirmed', 'Confirmed', 'Refuted', 'EnteredInError'];
export const ALLERGY_STATUS_OPTIONS: AllergyStatus[] = ['Active', 'Inactive', 'Resolved'];
