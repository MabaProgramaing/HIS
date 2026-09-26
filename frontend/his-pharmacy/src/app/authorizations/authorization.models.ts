import { FormularyStatus } from '../medications/medication.models';

/** What is being asked for (spec §3.3, §6; HIS-085). */
export type PharmacyAuthorizationKind = 'NonFormulary' | 'RestrictedMedication' | 'FormularyChange' | 'EmergencyOverride';

/**
 * Where the request stands. `PendingExternalApproval` exists because the decision is not pharmacy's:
 * the request has left for the shared workflow platform and pharmacy is waiting, which is a
 * different thing from "submitted and sitting here".
 */
export type PharmacyAuthorizationStatus =
  | 'Draft'
  | 'Submitted'
  | 'PendingExternalApproval'
  | 'Approved'
  | 'Rejected'
  | 'Returned'
  | 'Cancelled';

export interface PharmacyAuthorizationRequest {
  id: string;
  kind: PharmacyAuthorizationKind;
  status: PharmacyAuthorizationStatus;
  pharmacyOrderId: string | null;
  medicationDisplay: string | null;
  medicationConceptId: string | null;
  medicationGenericName: string | null;
  patientId: string | null;
  patientName: string | null;
  requestedByUserId: string;
  requestedByName: string;
  requestedAt: string;
  clinicalRationaleItemId: string | null;
  clinicalRationaleName: string | null;
  rationaleNote: string | null;
  requestedFormularyStatus: FormularyStatus | null;
  requestVersion: number;
  workflowInstanceId: string | null;
  workflowTaskId: string | null;
  correlationId: string | null;
  /** Where the platform's task lives. Null until an instance exists. */
  taskDeepLink: string | null;
  decidedAt: string | null;
  decisionReason: string | null;
  wasEmergencyOverride: boolean;
  overriddenAt: string | null;
  /** Whether this request lets the order proceed now. */
  authorizes: boolean;
}

export interface CreatePharmacyAuthorizationRequest {
  kind: PharmacyAuthorizationKind;
  medicationConceptId: string;
  pharmacyOrderId?: string | null;
  clinicalRationaleItemId?: string | null;
  rationaleNote?: string | null;
  requestedFormularyStatus?: FormularyStatus | null;
  submitImmediately?: boolean;
}

export interface RecordEmergencyOverrideRequest {
  pharmacyOrderId: string;
  reason: string;
  clinicalRationaleItemId?: string | null;
}
