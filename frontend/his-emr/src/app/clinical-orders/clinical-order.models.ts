export type OrderType =
  | 'Laboratory'
  | 'Imaging'
  | 'Medication'
  | 'Procedure'
  | 'Consultation'
  | 'Diet'
  | 'Activity'
  | 'Monitoring'
  | 'Nursing'
  | 'RespiratoryTherapy'
  | 'Other';

export type OrderPriority = 'Routine' | 'Urgent' | 'Stat';

export type OrderStatus = 'Draft' | 'Placed' | 'Accepted' | 'Scheduled' | 'InProgress' | 'Completed' | 'Resulted' | 'Cancelled' | 'Discontinued';

export interface ClinicalOrder {
  id: string;
  patientId: string;
  encounterId: string;
  orderType: OrderType;
  priority: OrderPriority;
  orderingProviderId: string;
  orderedAt: string;
  requestedAt: string | null;
  clinicalIndication: string;
  instructions: string | null;
  status: OrderStatus;
  cancellationReason: string | null;
  relatedDiagnosisId: string | null;
  labTestDefinitionId: string | null;
  radiologyStudyDefinitionId: string | null;
  procedureDefinitionId: string | null;
  orderableName: string | null;
}

export interface PlaceClinicalOrderRequest {
  patientId: string;
  encounterId: string;
  orderType: OrderType;
  priority: OrderPriority;
  clinicalIndication: string;
  requestedAt: string | null;
  instructions: string | null;
  relatedDiagnosisId: string | null;
  labTestDefinitionId?: string | null;
  radiologyStudyDefinitionId?: string | null;
  procedureDefinitionId?: string | null;
}

export const ORDER_TYPE_OPTIONS: OrderType[] = [
  'Laboratory',
  'Imaging',
  'Medication',
  'Procedure',
  'Consultation',
  'Diet',
  'Activity',
  'Monitoring',
  'Nursing',
  'RespiratoryTherapy',
  'Other',
];

export const ORDER_PRIORITY_OPTIONS: OrderPriority[] = ['Routine', 'Urgent', 'Stat'];

/** Forward-transition targets only -- Cancel/Discontinue are separate actions since they require a reason. */
export const ORDER_FORWARD_STATUS_OPTIONS: OrderStatus[] = ['Accepted', 'Scheduled', 'InProgress', 'Completed', 'Resulted'];
