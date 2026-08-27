export interface EndOfServicePolicy {
  id: string;
  facilityId: string | null;
  facilityName: string | null;
  daysPerYear: number;
  isActive: boolean;
  createdAt: string;
}

export interface CreateEndOfServicePolicyRequest {
  facilityId: string | null;
  daysPerYear: number;
}

export interface UpdateEndOfServicePolicyRequest {
  id: string;
  daysPerYear: number;
}
