import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export type AlertSeverity = 'Informational' | 'Warning' | 'Critical';

export interface DrugInteractionRule {
  id: string;
  leftMedicationDefinitionId: string | null;
  leftTherapeuticClassItemId: string | null;
  leftLabel: string;
  rightMedicationDefinitionId: string | null;
  rightTherapeuticClassItemId: string | null;
  rightLabel: string;
  severity: AlertSeverity;
  effect: string;
  management: string | null;
  source: string;
  isActive: boolean;
}

export interface AllergyCrossReactivityRule {
  id: string;
  allergenItemId: string;
  allergenLabel: string;
  medicationDefinitionId: string | null;
  therapeuticClassItemId: string | null;
  medicationLabel: string;
  severity: AlertSeverity;
  note: string | null;
  source: string;
  isActive: boolean;
}

export interface MedicationDoseRule {
  id: string;
  medicationDefinitionId: string;
  medicationLabel: string;
  route: string | null;
  minAgeYears: number | null;
  maxAgeYears: number | null;
  minSingleDose: number | null;
  maxSingleDose: number | null;
  maxSingleDosePerKg: number | null;
  doseUnitItemId: string | null;
  doseUnitLabel: string;
  source: string;
  isActive: boolean;
}

/** What the engine can actually check right now, so silence is never read as clearance. */
export interface DecisionSupportCoverage {
  activeInteractionRules: number;
  activeCrossReactivityRules: number;
  activeDoseRules: number;
  medicationsWithATherapeuticClass: number;
  totalMedications: number;
}

export interface DecisionSupportRules {
  interactions: DrugInteractionRule[];
  crossReactivity: AllergyCrossReactivityRule[];
  doseRules: MedicationDoseRule[];
  coverage: DecisionSupportCoverage;
}

export type DecisionSupportRuleType = 'interaction' | 'cross-reactivity' | 'dose';

export interface InteractionImportRow {
  leftMedicationCode: string | null;
  leftClassCode: string | null;
  leftLabel: string | null;
  rightMedicationCode: string | null;
  rightClassCode: string | null;
  rightLabel: string | null;
  severity: string;
  effect: string;
  management: string | null;
}

export interface CrossReactivityImportRow {
  allergenCode: string;
  medicationCode: string | null;
  classCode: string | null;
  severity: string;
  note: string | null;
}

export interface DoseRuleImportRow {
  medicationCode: string;
  doseUnitCode: string;
  route: string | null;
  minAgeYears: number | null;
  maxAgeYears: number | null;
  minSingleDose: number | null;
  maxSingleDose: number | null;
  maxSingleDosePerKg: number | null;
}

export interface ImportPayload {
  fileName: string;
  source: string;
  mode: 'Merge' | 'Replace';
  interactions: InteractionImportRow[];
  crossReactivity: CrossReactivityImportRow[];
  doseRules: DoseRuleImportRow[];
}

export interface ImportResult {
  batchId: string | null;
  applied: boolean;
  interactionCount: number;
  crossReactivityCount: number;
  doseRuleCount: number;
  errors: { section: string; rowNumber: number; error: string }[];
}

export interface ImportBatch {
  id: string;
  fileName: string;
  source: string;
  mode: string;
  importedBy: string;
  importedByName: string | null;
  importedAt: string;
  interactionCount: number;
  crossReactivityCount: number;
  doseRuleCount: number;
  isRetired: boolean;
  retiredAt: string | null;
}

@Injectable({ providedIn: 'root' })
export class DecisionSupportService {
  private readonly apiClient = inject(ApiClient);

  listRules(): Observable<DecisionSupportRules> {
    return this.apiClient.get<DecisionSupportRules>('/emr/decision-support/rules');
  }

  createInteraction(request: {
    leftLabel: string;
    rightLabel: string;
    severity: AlertSeverity;
    effect: string;
    source: string;
    leftMedicationDefinitionId: string | null;
    leftTherapeuticClassItemId: string | null;
    rightMedicationDefinitionId: string | null;
    rightTherapeuticClassItemId: string | null;
    management: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/decision-support/interactions', request, crypto.randomUUID());
  }

  createCrossReactivity(request: {
    allergenItemId: string;
    allergenLabel: string;
    medicationLabel: string;
    severity: AlertSeverity;
    source: string;
    medicationDefinitionId: string | null;
    therapeuticClassItemId: string | null;
    note: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/decision-support/cross-reactivity', request, crypto.randomUUID());
  }

  createDoseRule(request: {
    medicationDefinitionId: string;
    medicationLabel: string;
    doseUnitLabel: string;
    source: string;
    doseUnitItemId: string | null;
    route: string | null;
    minAgeYears: number | null;
    maxAgeYears: number | null;
    minSingleDose: number | null;
    maxSingleDose: number | null;
    maxSingleDosePerKg: number | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/decision-support/dose-rules', request, crypto.randomUUID());
  }

  exportRules(includeRetired = false): Observable<unknown> {
    return this.apiClient.get<unknown>('/emr/decision-support/export', { includeRetired });
  }

  import(payload: ImportPayload): Observable<ImportResult> {
    return this.apiClient.post<ImportResult>('/emr/decision-support/import', payload, crypto.randomUUID());
  }

  listBatches(): Observable<ImportBatch[]> {
    return this.apiClient.get<ImportBatch[]>('/emr/decision-support/import-batches');
  }

  retireBatch(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/decision-support/import-batches/${id}/retire`, {});
  }

  setActive(ruleType: DecisionSupportRuleType, id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/emr/decision-support/${ruleType}/${id}/active`, { isActive });
  }
}
