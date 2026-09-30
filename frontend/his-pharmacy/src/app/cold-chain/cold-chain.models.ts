/** What a pharmacist decided about stock that sat through an excursion (spec §37; HIS-080). */
export type ColdChainDecision = 'Pending' | 'Released' | 'Quarantined' | 'Destroyed';

/** What a refrigerated medicine left the pharmacy in. */
export type ColdChainPackaging =
  | 'InsulatedBagWithGelPack'
  | 'ValidatedShipper'
  | 'PatientSuppliedCoolBox'
  | 'NoneShortTransit';

export interface ColdChainReviewLot {
  id: string;
  stockLotId: string;
  lotNumber: string | null;
  expiryDate: string | null;
  inventoryItemId: string;
  itemCode: string;
  medicationProductId: string | null;
  productCode: string | null;
  medicationGenericName: string | null;
  quantityAtRisk: number;
  dispensesDuringExcursion: number;
  quarantineTransactionId: string | null;
}

/** One excursion waiting on a pharmacist's stability judgement. */
export interface ColdChainReview {
  id: string;
  temperatureExcursionId: string;
  excursionNumber: string;
  warehouseId: string;
  warehouseName: string;
  locationId: string | null;
  excursionStartedAt: string;
  excursionEndedAt: string | null;
  peakTemperatureCelsius: number;
  minAllowedCelsius: number | null;
  maxAllowedCelsius: number | null;
  decision: ColdChainDecision;
  decidedByUserId: string | null;
  decidedByName: string | null;
  decidedAt: string | null;
  decisionNotes: string | null;
  dispensesDuringExcursion: number;
  lots: ColdChainReviewLot[];
}

export interface ColdChainHandoff {
  id: string;
  dispenseId: string;
  dispenseNumber: string;
  pharmacyLocationId: string;
  patientId: string;
  patientName: string;
  packaging: ColdChainPackaging;
  minutesOutOfStorage: number;
  maxTransitMinutes: number | null;
  exceedsTransitAllowance: boolean;
  counselingProvided: boolean;
  handedOverByUserId: string;
  handedOverByName: string | null;
  handedOverAt: string;
  notes: string | null;
}

export interface ColdChainDecisionRequest {
  decision: Exclude<ColdChainDecision, 'Pending'>;
  notes?: string | null;
}

export interface ColdChainHandoffRequest {
  dispenseId: string;
  packaging: ColdChainPackaging;
  minutesOutOfStorage: number;
  counselingProvided: boolean;
  notes?: string | null;
}
