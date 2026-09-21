import { PharmacyOrderStatus } from '../queue/queue.models';

/** Who actually took the medicine away (spec §13; HIS-084). */
export type HandoverRecipientKind = 'Patient' | 'Representative' | 'Courier';

export type CounselingStatus = 'Done' | 'Refused' | 'Unable';

export type CounselingLanguage = 'English' | 'Arabic' | 'Interpreted';

/** One row of the counter's own queue: everything staff need, names included. */
export interface PickupQueueItem {
  pharmacyOrderId: string;
  pickupTicketId: string | null;
  ticketNumber: string | null;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  medicationDisplay: string;
  status: PharmacyOrderStatus;
  isCollectable: boolean;
  issuedAt: string | null;
  calledAt: string | null;
  collectedAt: string | null;
  waitingMinutes: number;
  dispenseId: string | null;
  dispenseNumber: string | null;
  isHandedOver: boolean;
  counselingRequired: boolean;
  counselingRecorded: boolean;
}

/**
 * One row of the waiting-area board. Ticket and readiness only — the server sends nothing that
 * identifies a patient or their treatment, and this type is the client-side statement of that.
 */
export interface PickupBoardEntry {
  ticketNumber: string;
  isReady: boolean;
  isCalled: boolean;
  issuedAt: string;
}

export interface PickupBoard {
  pharmacyLocationId: string;
  locationName: string;
  ready: PickupBoardEntry[];
  preparing: PickupBoardEntry[];
  generatedAt: string;
}

export interface DispenseHandover {
  id: string;
  dispenseId: string;
  patientId: string;
  recipientKind: HandoverRecipientKind;
  recipientName: string;
  identificationTypeItemId: string | null;
  identificationTypeName: string | null;
  identificationReference: string | null;
  relationshipItemId: string | null;
  relationshipName: string | null;
  signatureDocumentReference: string | null;
  handedOverAt: string;
  handedOverByUserId: string;
  handedOverByName: string;
  notes: string | null;
}

export interface RecordHandoverRequest {
  dispenseId: string;
  recipientKind: HandoverRecipientKind;
  recipientName: string;
  identificationTypeItemId?: string | null;
  identificationReference?: string | null;
  relationshipItemId?: string | null;
  signatureDocumentReference?: string | null;
  notes?: string | null;
}

export interface CounselingTopic {
  topicItemId: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
}

export interface CounselingRecord {
  id: string;
  dispenseId: string;
  patientId: string;
  pharmacistUserId: string;
  pharmacistName: string;
  status: CounselingStatus;
  language: CounselingLanguage;
  reasonItemId: string | null;
  reasonName: string | null;
  counseledAt: string;
  notes: string | null;
  topics: CounselingTopic[];
}

/** Whether this dispense needs counselling, why, and what has been recorded so far. */
export interface CounselingRequirement {
  dispenseId: string;
  isRequired: boolean;
  blocksHandover: boolean;
  hasControlled: boolean;
  hasHighAlert: boolean;
  hasHazardous: boolean;
  isFirstFill: boolean;
  record: CounselingRecord | null;
}

export interface RecordCounselingRequest {
  dispenseId: string;
  status: CounselingStatus;
  language: CounselingLanguage;
  topicItemIds?: string[] | null;
  reasonItemId?: string | null;
  notes?: string | null;
}

/** One medicine on the patient's leaflet. */
export interface MedicationInstructionLine {
  dispenseLineId: string;
  medicationName: string;
  brandName: string | null;
  strengthDisplay: string | null;
  doseFormName: string | null;
  quantity: number;
  doseInstruction: string | null;
  scheduleInstruction: string | null;
  routeInstruction: string | null;
  techniqueNote: string | null;
  precautions: string[];
  storageInstruction: string | null;
  expiryDate: string | null;
  lotNumber: string | null;
}

export interface MedicationInstructionSheet {
  dispenseId: string;
  dispenseNumber: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  language: CounselingLanguage;
  isRightToLeft: boolean;
  pharmacyLocationName: string;
  dispensedAt: string | null;
  lines: MedicationInstructionLine[];
  generalAdvice: string[];
}

export interface CounselingPolicy {
  id: string | null;
  facilityId: string | null;
  requireForControlled: boolean;
  requireForHighAlert: boolean;
  requireForHazardous: boolean;
  requireForFirstFill: boolean;
  blocksHandover: boolean;
  source: string;
}
