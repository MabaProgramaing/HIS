import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Employee } from '../employees/employee.models';
import { EmployeeDocument } from '../documents/document.models';
import { Contract } from '../contracts/contract.models';
import { AttendanceRecord } from '../attendance/attendance.models';
import { AttendanceAdjustmentRequest } from '../attendance-adjustments/attendance-adjustment.models';
import { RosterEntry, RosterPeriod } from '../rostering/roster.models';
import { ShiftSwapRequest } from '../shift-marketplace/shift-marketplace.models';
import { LeaveBalance } from '../leave-balances/leave-balances.models';
import { LeaveRequest } from '../leave-requests/leave-requests.models';
import { OvertimeRequest } from '../overtime/overtime.models';
import { Payslip } from '../payslips/payslips.models';
import { BenefitEnrollment } from '../benefits/benefits.models';
import { EmployeeDependent } from '../employee-dependents/employee-dependents.models';
import { EmployeeLoan } from '../loans/loans.models';
import { ExpenseClaim } from '../expense-claims/expense-claims.models';
import { TrainingEnrollment } from '../training/training.models';
import { Credential } from '../credentials/credential.models';
import { PerformanceGoal } from '../goals/goals.models';
import { PerformanceReview, SelfAssessmentRequest } from '../performance-reviews/performance-reviews.models';
import { GeneratedLetter } from '../letters/letter.models';
import { HrTicket } from '../hr-tickets/hr-tickets.models';
import { LeaveType } from '../leave-config/leave-config.models';
import { CostCenter } from '../cost-centers/cost-center.models';
import { Survey, SurveyDetail } from '../surveys/survey.models';
import { ResignationRequest } from '../resignation-requests/resignation-requests.models';
import {
  AddMyExpenseClaimLineRequest,
  CreateMyExpenseClaimRequest,
  CreateMyLeaveRequestBody,
  CreateMyOvertimeRequestBody,
  CreateShiftSwapRequestBody,
  SubmitAttendanceCorrectionRequest,
  SubmitMyResignationRequestBody,
  SubmitMySurveyResponseRequest,
  SubmitMyTicketRequest,
  UpdateMyContactInfoRequest,
} from './ess.models';

/** Thin wrapper over EssController (spec §90) -- every route resolves "which employee is this?" server-side, so no method here ever takes an employeeId. */
@Injectable({ providedIn: 'root' })
export class EssService {
  private readonly apiClient = inject(ApiClient);

  // ---- Profile ----

  getProfile(): Observable<Employee> {
    return this.apiClient.get<Employee>('/hr/ess/profile');
  }

  // ---- Lookups (for ESS forms -- an ordinary employee doesn't hold the admin read permission the
  // general leave-type/cost-center endpoints require, so these compose the same data via /hr/ess) ----

  listLeaveTypes(): Observable<LeaveType[]> {
    return this.apiClient.get<LeaveType[]>('/hr/ess/lookups/leave-types');
  }

  listCostCenters(): Observable<OffsetPagedResponse<CostCenter>> {
    return this.apiClient.get<OffsetPagedResponse<CostCenter>>('/hr/ess/lookups/cost-centers');
  }

  updateContactInfo(request: UpdateMyContactInfoRequest): Observable<void> {
    return this.apiClient.put<void>('/hr/ess/profile/contact-info', request);
  }

  // ---- Documents / Contracts ----

  listDocuments(documentType: number | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<EmployeeDocument>> {
    return this.apiClient.get<OffsetPagedResponse<EmployeeDocument>>('/hr/ess/documents', {
      documentType: documentType ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  listContracts(pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<Contract>> {
    return this.apiClient.get<OffsetPagedResponse<Contract>>('/hr/ess/contracts', { pageNumber, pageSize });
  }

  // ---- Attendance / Attendance Corrections ----

  listAttendance(dateFrom: string, dateTo: string, exceptionsOnly: boolean): Observable<AttendanceRecord[]> {
    return this.apiClient.get<AttendanceRecord[]>('/hr/ess/attendance', { dateFrom, dateTo, exceptionsOnly });
  }

  submitAttendanceCorrection(request: SubmitAttendanceCorrectionRequest): Observable<string> {
    return this.apiClient.post<string>('/hr/ess/attendance/corrections', request);
  }

  listAttendanceCorrections(status: number | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<AttendanceAdjustmentRequest>> {
    return this.apiClient.get<OffsetPagedResponse<AttendanceAdjustmentRequest>>('/hr/ess/attendance/corrections', {
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  // ---- Roster / Open Shifts / Shift Swap ----

  listRosterPeriods(): Observable<RosterPeriod[]> {
    return this.apiClient.get<RosterPeriod[]>('/hr/ess/roster/periods');
  }

  listMyRosterEntries(rosterPeriodId: string): Observable<RosterEntry[]> {
    return this.apiClient.get<RosterEntry[]>(`/hr/ess/roster/periods/${rosterPeriodId}/entries`);
  }

  listOpenShifts(rosterPeriodId: string): Observable<RosterEntry[]> {
    return this.apiClient.get<RosterEntry[]>(`/hr/ess/roster/periods/${rosterPeriodId}/open-shifts`);
  }

  createShiftSwapRequest(request: CreateShiftSwapRequestBody): Observable<string> {
    return this.apiClient.post<string>('/hr/ess/shift-swap-requests', request);
  }

  claimOpenShift(rosterEntryId: string, reason: string | null): Observable<string> {
    return this.apiClient.post<string>(`/hr/ess/open-shifts/${rosterEntryId}/claim`, { reason });
  }

  listMyShiftSwapRequests(status: number | null): Observable<ShiftSwapRequest[]> {
    return this.apiClient.get<ShiftSwapRequest[]>('/hr/ess/shift-swap-requests', { status: status ?? undefined });
  }

  cancelMyShiftSwapRequest(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/ess/shift-swap-requests/${id}/cancel`, {});
  }

  // ---- Leave ----

  listMyLeaveBalances(leaveTypeId: string | null, policyYear: number | null): Observable<LeaveBalance[]> {
    return this.apiClient.get<LeaveBalance[]>('/hr/ess/leave-balances', {
      leaveTypeId: leaveTypeId ?? undefined,
      policyYear: policyYear ?? undefined,
    });
  }

  createLeaveRequest(request: CreateMyLeaveRequestBody): Observable<string> {
    return this.apiClient.post<string>('/hr/ess/leave-requests', request);
  }

  listMyLeaveRequests(status: number | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<LeaveRequest>> {
    return this.apiClient.get<OffsetPagedResponse<LeaveRequest>>('/hr/ess/leave-requests', {
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  cancelLeaveRequest(id: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/ess/leave-requests/${id}/cancel`, { reason });
  }

  // ---- Overtime ----

  createOvertimeRequest(request: CreateMyOvertimeRequestBody): Observable<string> {
    return this.apiClient.post<string>('/hr/ess/overtime-requests', request);
  }

  listMyOvertimeRequests(status: number | null): Observable<OvertimeRequest[]> {
    return this.apiClient.get<OvertimeRequest[]>('/hr/ess/overtime-requests', { status: status ?? undefined });
  }

  // ---- Resignation ----

  submitResignationRequest(request: SubmitMyResignationRequestBody): Observable<string> {
    return this.apiClient.post<string>('/hr/ess/resignation-requests', request);
  }

  listMyResignationRequests(): Observable<ResignationRequest[]> {
    return this.apiClient.get<ResignationRequest[]>('/hr/ess/resignation-requests');
  }

  // ---- Payslips / Benefits / Dependents / Loans ----

  listMyPayslips(payrollRunId: string | null): Observable<Payslip[]> {
    return this.apiClient.get<Payslip[]>('/hr/ess/payslips', { payrollRunId: payrollRunId ?? undefined });
  }

  listMyBenefits(pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<BenefitEnrollment>> {
    return this.apiClient.get<OffsetPagedResponse<BenefitEnrollment>>('/hr/ess/benefits', { pageNumber, pageSize });
  }

  listMyDependents(): Observable<EmployeeDependent[]> {
    return this.apiClient.get<EmployeeDependent[]>('/hr/ess/dependents');
  }

  listMyLoans(status: number | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<EmployeeLoan>> {
    return this.apiClient.get<OffsetPagedResponse<EmployeeLoan>>('/hr/ess/loans', {
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  // ---- Expenses ----

  createExpenseClaim(request: CreateMyExpenseClaimRequest): Observable<string> {
    return this.apiClient.post<string>('/hr/ess/expense-claims', request);
  }

  addExpenseClaimLine(expenseClaimId: string, request: AddMyExpenseClaimLineRequest): Observable<string> {
    return this.apiClient.post<string>(`/hr/ess/expense-claims/${expenseClaimId}/lines`, request);
  }

  submitExpenseClaim(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/ess/expense-claims/${id}/submit`, {});
  }

  listMyExpenseClaims(status: number | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<ExpenseClaim>> {
    return this.apiClient.get<OffsetPagedResponse<ExpenseClaim>>('/hr/ess/expense-claims', {
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  // ---- Training / Credentials / Goals / Performance / Letters ----

  listMyTraining(status: number | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<TrainingEnrollment>> {
    return this.apiClient.get<OffsetPagedResponse<TrainingEnrollment>>('/hr/ess/training', {
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  listMyCredentials(pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<Credential>> {
    return this.apiClient.get<OffsetPagedResponse<Credential>>('/hr/ess/credentials', { pageNumber, pageSize });
  }

  listMyGoals(cycleId: string | null, status: number | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<PerformanceGoal>> {
    return this.apiClient.get<OffsetPagedResponse<PerformanceGoal>>('/hr/ess/goals', {
      cycleId: cycleId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  listMyPerformanceReviews(
    cycleId: string | null,
    status: number | null,
    pageNumber = 1,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<PerformanceReview>> {
    return this.apiClient.get<OffsetPagedResponse<PerformanceReview>>('/hr/ess/performance-reviews', {
      cycleId: cycleId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  submitMyPerformanceReviewSelfAssessment(reviewId: string, request: SelfAssessmentRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/ess/performance-reviews/${reviewId}/self-assessment`, request);
  }

  listMyLetters(pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<GeneratedLetter>> {
    return this.apiClient.get<OffsetPagedResponse<GeneratedLetter>>('/hr/ess/letters', { pageNumber, pageSize });
  }

  // ---- HR Requests (Service Desk) ----

  submitTicket(request: SubmitMyTicketRequest): Observable<string> {
    return this.apiClient.post<string>('/hr/ess/tickets', request);
  }

  listMyTickets(status: number | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<HrTicket>> {
    return this.apiClient.get<OffsetPagedResponse<HrTicket>>('/hr/ess/tickets', {
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getMyTicketById(id: string): Observable<HrTicket> {
    return this.apiClient.get<HrTicket>(`/hr/ess/tickets/${id}`);
  }

  addMyTicketComment(ticketId: string, body: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/ess/tickets/${ticketId}/comments`, { body });
  }

  // ---- Surveys ----

  listActiveSurveys(pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<Survey>> {
    return this.apiClient.get<OffsetPagedResponse<Survey>>('/hr/ess/surveys', { pageNumber, pageSize });
  }

  /** A baseline employee's own view of one survey's questions -- gated on hr:ess:access, not the admin
   * hr:surveys:read `SurveyService.getById` needs, so any employee can actually render a response form. */
  getSurveyById(surveyId: string): Observable<SurveyDetail> {
    return this.apiClient.get<SurveyDetail>(`/hr/ess/surveys/${surveyId}`);
  }

  submitSurveyResponse(surveyId: string, request: SubmitMySurveyResponseRequest): Observable<string> {
    return this.apiClient.post<string>(`/hr/ess/surveys/${surveyId}/responses`, request);
  }
}
