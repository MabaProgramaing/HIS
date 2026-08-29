/** `name` must match the GreenLand.Domain.Entities.Hr.HrRequestInitiator enum member exactly -- the API returns AllowedInitiator.ToString(). */
export const HR_REQUEST_INITIATORS = [
  { value: 1, name: 'Employee', translationKey: 'employee' },
  { value: 2, name: 'Manager', translationKey: 'manager' },
  { value: 3, name: 'HrOnly', translationKey: 'hrOnly' },
] as const;

export interface HrRequestType {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  allowedInitiator: string;
  requiresAttachment: boolean;
  description: string | null;
  isActive: boolean;
}

export interface CreateHrRequestTypeRequest {
  code: string;
  name: string;
  allowedInitiator: number;
  requiresAttachment: boolean;
  arabicName: string | null;
  description: string | null;
}
