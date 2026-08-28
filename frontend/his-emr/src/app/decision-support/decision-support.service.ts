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

  setActive(ruleType: DecisionSupportRuleType, id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/emr/decision-support/${ruleType}/${id}/active`, { isActive });
  }
}
