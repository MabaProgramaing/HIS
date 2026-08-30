/** `name` must match the GreenLand.Domain.Entities.Hr.PayrollBankBatchStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `payrollBankPayments.batchStatuses.*` in the i18n catalogs. */
export const PAYROLL_BANK_BATCH_STATUSES = [
  { value: 1, name: 'Generated', translationKey: 'generated' },
  { value: 2, name: 'Submitted', translationKey: 'submitted' },
  { value: 3, name: 'Reconciled', translationKey: 'reconciled' },
  { value: 4, name: 'PartiallyReconciled', translationKey: 'partiallyReconciled' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PayrollBankPaymentLineStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `payrollBankPayments.lineStatuses.*` in the i18n catalogs. */
export const PAYROLL_BANK_PAYMENT_LINE_STATUSES = [
  { value: 1, name: 'Pending', translationKey: 'pending' },
  { value: 2, name: 'Paid', translationKey: 'paid' },
  { value: 3, name: 'Rejected', translationKey: 'rejected' },
] as const;

export interface PayrollBankBatch {
  id: string;
  payrollRunId: string;
  payrollRunNumber: string;
  batchNumber: string;
  bankName: string | null;
  status: string;
  generatedAt: string;
}

export interface PayrollBankPaymentLine {
  id: string;
  payrollBankBatchId: string;
  employeeId: string;
  employeeName: string;
  amount: number;
  bankAccountNumberSnapshot: string | null;
  status: string;
  rejectionReason: string | null;
}

export interface GeneratePayrollBankBatchRequest {
  payrollRunId: string;
  batchNumber: string;
  bankName: string | null;
}
