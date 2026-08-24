/** `name` must match the GreenLand.Domain.Entities.Hr.HolidayType enum member exactly -- the API returns Type.ToString(). */
export const HOLIDAY_TYPES = [
  { value: 1, name: 'Public', label: 'Public' },
  { value: 2, name: 'Company', label: 'Company' },
  { value: 3, name: 'Facility', label: 'Facility' },
  { value: 4, name: 'Religious', label: 'Religious' },
  { value: 5, name: 'Custom', label: 'Custom' },
] as const;

export interface PublicHoliday {
  id: string;
  facilityId: string | null;
  facilityName: string | null;
  holidayDate: string;
  name: string;
  type: string;
  isActive: boolean;
}

export interface CreatePublicHolidayRequest {
  facilityId: string | null;
  holidayDate: string;
  name: string;
  type: number;
}

export interface UpdatePublicHolidayRequest {
  id: string;
  holidayDate: string;
  name: string;
  type: number;
}
