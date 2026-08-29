export interface UpdateMyContactInfoRequest {
  phoneNumber: string | null;
  mobileNumber: string | null;
  personalEmail: string | null;
  workEmail: string | null;
  addressLine: string | null;
  city: string | null;
  country: string | null;
}

export interface SubmitAttendanceCorrectionRequest {
  attendanceDate: string;
  adjustmentType: number;
  requestedCheckInAt: string | null;
  requestedCheckOutAt: string | null;
  reason: string;
}

export interface CreateShiftSwapRequestBody {
  requesterEntryId: string;
  targetEmployeeId: string;
  targetEntryId: string;
  reason: string | null;
}

export interface CreateMyLeaveRequestBody {
  leaveTypeId: string;
  startDate: string;
  endDate: string;
  isHalfDay: boolean;
  reason: string | null;
  attachmentDocumentId: string | null;
}

export interface CreateMyOvertimeRequestBody {
  type: number;
  overtimeDate: string;
  requestedHours: number;
  reason: string | null;
}

export interface SubmitMyResignationRequestBody {
  requestedLastWorkingDate: string;
  reason: string | null;
}

export interface CreateMyExpenseClaimRequest {
  currency: string;
  costCenterId: string | null;
}

export interface AddMyExpenseClaimLineRequest {
  category: number;
  amount: number;
  currency: string;
  description: string | null;
}

export interface SubmitMyTicketRequest {
  category: number;
  priority: number;
  subject: string;
  description: string;
}

export interface SubmitMySurveyAnswer {
  surveyQuestionId: string;
  answerText: string | null;
  answerRating: number | null;
}

export interface SubmitMySurveyResponseRequest {
  answers: SubmitMySurveyAnswer[];
}
