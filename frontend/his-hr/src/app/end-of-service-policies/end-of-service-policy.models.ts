export interface EndOfServicePolicy {
  id: string;
  facilityId: string | null;
  facilityName: string | null;
  daysPerYear: number;
  effectiveFrom: string;
  isActive: boolean;
  createdAt: string;
}

export interface CreateEndOfServicePolicyRequest {
  facilityId: string | null;
  effectiveFrom: string;
  daysPerYear: number;
}

export interface ReviseEndOfServicePolicyRequest {
  previousPolicyId: string;
  effectiveFrom: string;
  daysPerYear: number;
}
