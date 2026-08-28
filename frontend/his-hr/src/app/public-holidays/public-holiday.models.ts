/** `name` must match the GreenLand.Domain.Entities.Hr.HolidayType enum member exactly -- the API returns Type.ToString().
 * `translationKey` maps to `publicHolidays.types.*` in the i18n catalogs. */
export const HOLIDAY_TYPES = [
  { value: 1, name: 'Public', translationKey: 'public' },
  { value: 2, name: 'Company', translationKey: 'company' },
  { value: 3, name: 'Facility', translationKey: 'facility' },
  { value: 4, name: 'Religious', translationKey: 'religious' },
  { value: 5, name: 'Custom', translationKey: 'custom' },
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
