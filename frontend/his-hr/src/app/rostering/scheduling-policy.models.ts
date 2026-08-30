export interface SchedulingPolicy {
  id: string;
  facilityId: string | null;
  facilityName: string | null;
  minimumRestHours: number;
  maxConsecutiveDays: number;
  effectiveFrom: string;
  isActive: boolean;
  createdAt: string;
}

export interface CreateSchedulingPolicyRequest {
  facilityId: string | null;
  effectiveFrom: string;
  minimumRestHours: number;
  maxConsecutiveDays: number;
}

export interface ReviseSchedulingPolicyRequest {
  previousPolicyId: string;
  effectiveFrom: string;
  minimumRestHours: number;
  maxConsecutiveDays: number;
}
