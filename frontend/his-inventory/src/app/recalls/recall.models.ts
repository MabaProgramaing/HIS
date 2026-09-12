export type RecallSource = 'Manufacturer' | 'Supplier' | 'RegulatoryAuthority' | 'Internal';

/** Class I means a reasonable probability of serious harm; Class III, unlikely to cause harm. */
export type RecallClassification = 'ClassI' | 'ClassII' | 'ClassIII';

export type ProductRecallStatus = 'Draft' | 'Active' | 'Closed' | 'Cancelled';

export interface ProductRecall {
  id: string;
  number: string;
  externalReference: string | null;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  source: RecallSource;
  classification: RecallClassification;
  status: ProductRecallStatus;
  reason: string;
  noticeText: string | null;
  supplierId: string | null;
  manufacturerId: string | null;
  announcedAt: string;
  activatedAt: string | null;
  closedAt: string | null;
  closureNote: string | null;
  totalQuantityBlocked: number;
  affectedLotCount: number;
  createdAt: string;
}

export interface ProductRecallLot {
  id: string;
  stockLotId: string;
  lotNumber: string | null;
  quantityBlocked: number;
}

/** Identifiers only — the patient record lives elsewhere and stays there. */
export interface RecallAffectedPatient {
  patientId: string;
  encounterId: string | null;
  stockLotId: string;
  lotNumber: string | null;
  quantity: number;
  consumedAt: string;
}

export interface RecallImpact {
  productRecallId: string;
  number: string;
  status: ProductRecallStatus;
  blockedLots: ProductRecallLot[];
  totalQuantityBlocked: number;
  affectedPatients: RecallAffectedPatient[];
}

export interface CreateRecallRequest {
  itemId: string;
  source: RecallSource;
  classification: RecallClassification;
  reason: string;
  externalReference: string | null;
  noticeText: string | null;
  supplierId: string | null;
  manufacturerId: string | null;
}

export const RECALL_SOURCES: readonly RecallSource[] = [
  'Manufacturer',
  'Supplier',
  'RegulatoryAuthority',
  'Internal',
];

export const RECALL_CLASSIFICATIONS: readonly RecallClassification[] = ['ClassI', 'ClassII', 'ClassIII'];

export const RECALL_STATUSES: readonly ProductRecallStatus[] = ['Draft', 'Active', 'Closed', 'Cancelled'];

/** Totals over every recall the list filters match, not only the rows on screen. */
export interface RecallSummary {
  totalRecalls: number;
  openRecalls: number;
  quantityBlocked: number;
  batchesAffected: number;
}
