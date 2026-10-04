export type PrepaidScheduleType = 'PrepaidExpense' | 'DeferredRevenue';

export interface PrepaidScheduleLine {
  id: string;
  fiscalPeriodId: string;
  fiscalPeriodName: string;
  amount: number;
  recognized: boolean;
  journalEntryId: string | null;
}

export interface PrepaidSchedule {
  id: string;
  number: string;
  type: PrepaidScheduleType;
  prepaidAccountId: string;
  prepaidAccountCode: string;
  prepaidAccountName: string;
  recognitionAccountId: string;
  recognitionAccountCode: string;
  recognitionAccountName: string;
  description: string | null;
  totalAmount: number;
  lines: PrepaidScheduleLine[];
}

export interface PrepaidScheduleSummary {
  id: string;
  number: string;
  type: PrepaidScheduleType;
  description: string | null;
  totalAmount: number;
  lineCount: number;
  recognizedLineCount: number;
}

export interface CreatePrepaidScheduleLineInput {
  fiscalPeriodId: string;
  amount: number;
}

export interface CreatePrepaidScheduleRequest {
  type: PrepaidScheduleType;
  prepaidAccountId: string;
  recognitionAccountId: string;
  description: string | null;
  lines: CreatePrepaidScheduleLineInput[];
  /** The group company it belongs to; null in a single-company setup. */
  companyId: string | null;
}

export interface RecognizeLineRequest {
  entryDate: string;
}

export const PREPAID_SCHEDULE_TYPES: PrepaidScheduleType[] = ['PrepaidExpense', 'DeferredRevenue'];
