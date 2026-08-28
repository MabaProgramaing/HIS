/** `name` must match the GreenLand.Domain.Entities.Hr.LetterType enum member exactly -- the API returns Type.ToString().
 * `translationKey` maps to `letters.types.*` in the i18n catalogs. */
export const LETTER_TYPES = [
  { value: 0, name: 'EmploymentCertificate', translationKey: 'employmentCertificate' },
  { value: 1, name: 'SalaryCertificate', translationKey: 'salaryCertificate' },
  { value: 2, name: 'ExperienceCertificate', translationKey: 'experienceCertificate' },
  { value: 3, name: 'PromotionLetter', translationKey: 'promotionLetter' },
  { value: 4, name: 'TransferLetter', translationKey: 'transferLetter' },
  { value: 5, name: 'WarningLetter', translationKey: 'warningLetter' },
  { value: 6, name: 'OfferLetter', translationKey: 'offerLetter' },
  { value: 7, name: 'ContractLetter', translationKey: 'contractLetter' },
  { value: 8, name: 'TerminationLetter', translationKey: 'terminationLetter' },
  { value: 9, name: 'LeaveConfirmation', translationKey: 'leaveConfirmation' },
  { value: 10, name: 'BankLetter', translationKey: 'bankLetter' },
] as const;

export const LETTER_PLACEHOLDERS = [
  'EmployeeFullName',
  'EmployeeArabicName',
  'EmployeeNumber',
  'NationalId',
  'Nationality',
  'Gender',
  'JobTitle',
  'PositionCode',
  'Department',
  'Facility',
  'OrganizationName',
  'HireDate',
  'TodayDate',
  'BaseSalary',
  'ContractType',
  'ContractStartDate',
  'ContractEndDate',
] as const;

export interface LetterTemplate {
  id: string;
  code: string;
  name: string;
  letterType: string;
  bodyTemplate: string;
  isActive: boolean;
  createdAt: string;
}

export interface CreateLetterTemplateRequest {
  code: string;
  name: string;
  letterType: number;
  bodyTemplate: string;
}

export interface GeneratedLetter {
  id: string;
  letterNumber: string;
  templateId: string;
  templateName: string;
  letterType: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  renderedContent: string;
  generatedBy: string;
  createdAt: string;
}
