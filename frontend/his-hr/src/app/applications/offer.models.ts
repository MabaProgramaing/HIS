import { CONTRACT_TYPES } from '../contracts/contract.models';

export { CONTRACT_TYPES };

/** `name` must match the GreenLand.Domain.Entities.Hr.OfferStatus enum member exactly -- the API returns
 * Status.ToString(). `translationKey` maps to `applications.offerStatuses.*` in the i18n catalogs. */
export const OFFER_STATUSES = [
  { value: 1, name: 'Draft', translationKey: 'draft' },
  { value: 2, name: 'PendingApproval', translationKey: 'pendingApproval' },
  { value: 3, name: 'Approved', translationKey: 'approved' },
  { value: 4, name: 'Sent', translationKey: 'sent' },
  { value: 5, name: 'Accepted', translationKey: 'accepted' },
  { value: 6, name: 'Declined', translationKey: 'declined' },
  { value: 7, name: 'Withdrawn', translationKey: 'withdrawn' },
  { value: 8, name: 'Expired', translationKey: 'expired' },
  { value: 9, name: 'Superseded', translationKey: 'superseded' },
] as const;

/** `CONTRACT_TYPES` (imported above) has no `translationKey` -- it's owned by the contracts feature and shared
 * across pages outside this directory. This local map lets application-detail translate contract type labels
 * without modifying that shared model. Maps to `applications.contractTypes.*` in the i18n catalogs. */
export const CONTRACT_TYPE_TRANSLATION_KEYS: Record<string, string> = {
  Permanent: 'permanent',
  FixedTerm: 'fixedTerm',
  Temporary: 'temporary',
  Consultancy: 'consultancy',
  PartTime: 'partTime',
  Training: 'training',
  Locum: 'locum',
};

export interface Offer {
  id: string;
  offerNumber: string;
  applicationId: string;
  version: number;
  supersedesOfferId: string | null;
  positionId: string;
  positionCode: string;
  contractType: string;
  salary: number;
  allowancesTotal: number | null;
  benefitsSummary: string | null;
  joiningDate: string;
  probationMonths: number | null;
  conditions: string | null;
  expiryDate: string | null;
  status: string;
  approvedByEmployeeId: string | null;
  approvedByEmployeeName: string | null;
  approvedAt: string | null;
  sentAt: string | null;
  respondedAt: string | null;
  candidateSignedAt: string | null;
  declineReason: string | null;
  withdrawReason: string | null;
  createdAt: string;
}

export interface CreateOfferRequest {
  applicationId: string;
  positionId: string;
  contractType: number;
  salary: number;
  allowancesTotal: number | null;
  benefitsSummary: string | null;
  joiningDate: string;
  probationMonths: number | null;
  conditions: string | null;
  expiryDate: string | null;
}

export interface ReviseOfferRequest {
  offerId: string;
  positionId: string;
  contractType: number;
  salary: number;
  allowancesTotal: number | null;
  benefitsSummary: string | null;
  joiningDate: string;
  probationMonths: number | null;
  conditions: string | null;
  expiryDate: string | null;
}
