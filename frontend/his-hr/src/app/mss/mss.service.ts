import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Employee } from '../employees/employee.models';
import { EmployeeDocument } from '../documents/document.models';
import { AttendanceRecord } from '../attendance/attendance.models';
import { AttendanceAdjustmentRequest } from '../attendance-adjustments/attendance-adjustment.models';
import { RosterEntry, RosterPeriod } from '../rostering/roster.models';
import { ShiftSwapRequest } from '../shift-marketplace/shift-marketplace.models';
import { LeaveRequest } from '../leave-requests/leave-requests.models';
import { OvertimeRequest } from '../overtime/overtime.models';
import { ProbationRecordSummary } from '../probation/probation.models';
import { PerformanceReview } from '../performance-reviews/performance-reviews.models';
import { PerformanceGoal } from '../goals/goals.models';
import { TrainingComplianceRow } from '../training/training.models';
import { Credential } from '../credentials/credential.models';
import { CompensationChangeRequest } from '../compensation-requests/compensation-requests.models';
import { Requisition } from '../requisitions/requisition.models';
import { WorkforcePlanningSummary } from '../workforce-planning/workforce-planning.models';
import { WorkforceCostingReport } from '../workforce-costing/workforce-costing.models';

/** Thin wrapper over MssController (spec §91). "Team" is always the caller's own direct reports -- resolved server-side, never a client-supplied id. */
@Injectable({ providedIn: 'root' })
export class MssService {
  private readonly apiClient = inject(ApiClient);

  // ---- Team Profile / Attendance / Roster ----

  getTeamProfile(): Observable<Employee[]> {
    return this.apiClient.get<Employee[]>('/hr/mss/team/profile');
  }

  listTeamAttendance(dateFrom: string, dateTo: string, exceptionsOnly: boolean): Observable<AttendanceRecord[]> {
    return this.apiClient.get<AttendanceRecord[]>('/hr/mss/team/attendance', { dateFrom, dateTo, exceptionsOnly });
  }

  listTeamRosterPeriods(): Observable<RosterPeriod[]> {
    return this.apiClient.get<RosterPeriod[]>('/hr/mss/team/roster/periods');
  }

  listTeamRosterEntries(rosterPeriodId: string): Observable<RosterEntry[]> {
    return this.apiClient.get<RosterEntry[]>(`/hr/mss/team/roster/periods/${rosterPeriodId}/entries`);
  }

  // ---- Approvals ----

  listPendingLeaveApprovals(): Observable<LeaveRequest[]> {
    return this.apiClient.get<LeaveRequest[]>('/hr/mss/approvals/leave');
  }

  approveLeaveRequest(id: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/mss/approvals/leave/${id}/approve`, { comments });
  }

  rejectLeaveRequest(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/mss/approvals/leave/${id}/reject`, { reason });
  }

  listPendingAttendanceCorrectionApprovals(): Observable<AttendanceAdjustmentRequest[]> {
    return this.apiClient.get<AttendanceAdjustmentRequest[]>('/hr/mss/approvals/attendance-corrections');
  }

  approveAttendanceCorrection(id: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/mss/approvals/attendance-corrections/${id}/approve`, { comments });
  }

  rejectAttendanceCorrection(id: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/mss/approvals/attendance-corrections/${id}/reject`, { comments });
  }

  listPendingOvertimeApprovals(): Observable<OvertimeRequest[]> {
    return this.apiClient.get<OvertimeRequest[]>('/hr/mss/approvals/overtime');
  }

  approveOvertimeRequest(id: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/mss/approvals/overtime/${id}/approve`, { comments });
  }

  rejectOvertimeRequest(id: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/mss/approvals/overtime/${id}/reject`, { comments });
  }

  listPendingShiftSwapApprovals(): Observable<ShiftSwapRequest[]> {
    return this.apiClient.get<ShiftSwapRequest[]>('/hr/mss/approvals/shift-swap');
  }

  approveShiftSwapRequest(id: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/mss/approvals/shift-swap/${id}/approve`, { comments });
  }

  rejectShiftSwapRequest(id: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/mss/approvals/shift-swap/${id}/reject`, { comments });
  }

  // ---- Team Documents / Probation / Performance / Goals ----

  listTeamDocuments(pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<EmployeeDocument>> {
    return this.apiClient.get<OffsetPagedResponse<EmployeeDocument>>('/hr/mss/team/documents', { pageNumber, pageSize });
  }

  listTeamProbation(pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<ProbationRecordSummary>> {
    return this.apiClient.get<OffsetPagedResponse<ProbationRecordSummary>>('/hr/mss/team/probation', { pageNumber, pageSize });
  }

  listTeamPerformanceReviews(pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<PerformanceReview>> {
    return this.apiClient.get<OffsetPagedResponse<PerformanceReview>>('/hr/mss/team/performance-reviews', { pageNumber, pageSize });
  }

  listTeamGoals(pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<PerformanceGoal>> {
    return this.apiClient.get<OffsetPagedResponse<PerformanceGoal>>('/hr/mss/team/goals', { pageNumber, pageSize });
  }

  // ---- Training Compliance / Credential Expiry ----

  getTeamTrainingCompliance(pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<TrainingComplianceRow>> {
    return this.apiClient.get<OffsetPagedResponse<TrainingComplianceRow>>('/hr/mss/team/training-compliance', { pageNumber, pageSize });
  }

  getTeamCredentialExpiry(daysAhead = 90): Observable<Credential[]> {
    return this.apiClient.get<Credential[]>('/hr/mss/team/credential-expiry', { daysAhead });
  }

  // ---- Headcount, Requisitions, Salary Review, Workforce Cost ----

  getTeamHeadcount(periodStart: string, periodEnd: string): Observable<WorkforcePlanningSummary> {
    return this.apiClient.get<WorkforcePlanningSummary>('/hr/mss/team/headcount', { periodStart, periodEnd });
  }

  listOpenRequisitions(status: number | null, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<Requisition>> {
    return this.apiClient.get<OffsetPagedResponse<Requisition>>('/hr/mss/team/requisitions', {
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  listPendingSalaryReviews(pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<CompensationChangeRequest>> {
    return this.apiClient.get<OffsetPagedResponse<CompensationChangeRequest>>('/hr/mss/team/salary-reviews', { pageNumber, pageSize });
  }

  getTeamWorkforceCost(periodStart: string, periodEnd: string): Observable<WorkforceCostingReport> {
    return this.apiClient.get<WorkforceCostingReport>('/hr/mss/team/workforce-cost', { periodStart, periodEnd });
  }
}
