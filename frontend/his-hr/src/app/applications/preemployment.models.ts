/** `name` must match the GreenLand.Domain.Entities.Hr.PreEmploymentCheckStatus enum member exactly.
 * `translationKey` maps to `applications.checkStatuses.*` in the i18n catalogs. */
export const PRE_EMPLOYMENT_CHECK_STATUSES = [
  { value: 1, name: 'NotStarted', translationKey: 'notStarted' },
  { value: 2, name: 'InProgress', translationKey: 'inProgress' },
  { value: 3, name: 'Passed', translationKey: 'passed' },
  { value: 4, name: 'Failed', translationKey: 'failed' },
  { value: 5, name: 'Waived', translationKey: 'waived' },
  { value: 6, name: 'NotApplicable', translationKey: 'notApplicable' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PreEmploymentCheckType enum member exactly -- the API
 * returns CheckType.ToString(). `translationKey` maps to `applications.checkTypes.*` in the i18n catalogs. */
export const PRE_EMPLOYMENT_CHECK_TYPES = [
  { value: 1, name: 'IdentityVerification', translationKey: 'identityVerification' },
  { value: 2, name: 'BackgroundCheck', translationKey: 'backgroundCheck' },
  { value: 3, name: 'ReferenceCheck', translationKey: 'referenceCheck' },
  { value: 4, name: 'CredentialVerification', translationKey: 'credentialVerification' },
  { value: 5, name: 'LicenseVerification', translationKey: 'licenseVerification' },
  { value: 6, name: 'MedicalFitness', translationKey: 'medicalFitness' },
  { value: 7, name: 'VaccinationRequirement', translationKey: 'vaccinationRequirement' },
  { value: 8, name: 'PoliceClearance', translationKey: 'policeClearance' },
  { value: 9, name: 'EducationVerification', translationKey: 'educationVerification' },
  { value: 10, name: 'WorkEligibility', translationKey: 'workEligibility' },
  { value: 11, name: 'VisaWorkPermit', translationKey: 'visaWorkPermit' },
] as const;

export interface PreEmploymentCheck {
  id: string;
  applicationId: string;
  checkType: string;
  status: string;
  verifiedByEmployeeId: string | null;
  verifiedByEmployeeName: string | null;
  verifiedAt: string | null;
  notes: string | null;
}
