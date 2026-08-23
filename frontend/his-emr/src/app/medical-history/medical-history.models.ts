export type SocialHistoryCategory =
  | 'Smoking'
  | 'Alcohol'
  | 'SubstanceUse'
  | 'Occupation'
  | 'LivingSituation'
  | 'PhysicalActivity'
  | 'Diet'
  | 'Other';

export interface PastMedicalHistoryEntry {
  id: string;
  condition: string;
  codeSystem: string | null;
  code: string | null;
  codeDisplay: string | null;
  onsetDate: string | null;
  notes: string | null;
  status: string;
}

export interface FamilyHistoryEntry {
  id: string;
  relationship: string;
  condition: string;
  codeSystem: string | null;
  code: string | null;
  codeDisplay: string | null;
  ageOfOnset: number | null;
  notes: string | null;
}

export interface SocialHistoryEntry {
  id: string;
  category: SocialHistoryCategory;
  detail: string;
  recordedAt: string;
}

export interface MedicalHistory {
  pastMedicalHistory: PastMedicalHistoryEntry[];
  familyHistory: FamilyHistoryEntry[];
  socialHistory: SocialHistoryEntry[];
}

export const SOCIAL_HISTORY_CATEGORY_OPTIONS: SocialHistoryCategory[] = [
  'Smoking',
  'Alcohol',
  'SubstanceUse',
  'Occupation',
  'LivingSituation',
  'PhysicalActivity',
  'Diet',
  'Other',
];
