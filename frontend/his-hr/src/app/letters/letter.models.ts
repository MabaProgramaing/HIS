/** `name` must match the GreenLand.Domain.Entities.Hr.LetterType enum member exactly. */
export const LETTER_TYPES = [
  { value: 0, name: 'EmploymentCertificate', label: 'Employment Certificate' },
  { value: 1, name: 'SalaryCertificate', label: 'Salary Certificate' },
  { value: 2, name: 'ExperienceCertificate', label: 'Experience Certificate' },
  { value: 3, name: 'PromotionLetter', label: 'Promotion Letter' },
  { value: 4, name: 'TransferLetter', label: 'Transfer Letter' },
  { value: 5, name: 'WarningLetter', label: 'Warning Letter' },
  { value: 6, name: 'OfferLetter', label: 'Offer Letter' },
  { value: 7, name: 'ContractLetter', label: 'Contract' },
  { value: 8, name: 'TerminationLetter', label: 'Termination Letter' },
  { value: 9, name: 'LeaveConfirmation', label: 'Leave Confirmation' },
  { value: 10, name: 'BankLetter', label: 'Bank Letter' },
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
