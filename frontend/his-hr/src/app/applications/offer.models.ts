import { CONTRACT_TYPES } from '../contracts/contract.models';

export { CONTRACT_TYPES };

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
