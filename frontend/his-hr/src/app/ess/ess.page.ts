import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EmployeeDocument, DOCUMENT_TYPES } from '../documents/document.models';
import { Contract } from '../contracts/contract.models';
import { AttendanceRecord } from '../attendance/attendance.models';
import { AttendanceAdjustmentRequest, ADJUSTMENT_TYPES } from '../attendance-adjustments/attendance-adjustment.models';
import { RosterEntry, RosterPeriod } from '../rostering/roster.models';
import { ShiftSwapRequest } from '../shift-marketplace/shift-marketplace.models';
import { LeaveBalance } from '../leave-balances/leave-balances.models';
import { LeaveRequest } from '../leave-requests/leave-requests.models';
import { LeaveType } from '../leave-config/leave-config.models';
import { OvertimeRequest, OVERTIME_TYPES } from '../overtime/overtime.models';
import { Payslip } from '../payslips/payslips.models';
import { BenefitEnrollment } from '../benefits/benefits.models';
import { EmployeeDependent } from '../employee-dependents/employee-dependents.models';
import { EmployeeLoan } from '../loans/loans.models';
import { ExpenseClaim, EXPENSE_CATEGORIES } from '../expense-claims/expense-claims.models';
import { CostCenter } from '../cost-centers/cost-center.models';
import { TrainingEnrollment } from '../training/training.models';
import { Credential } from '../credentials/credential.models';
import { PerformanceGoal } from '../goals/goals.models';
import { PerformanceReview } from '../performance-reviews/performance-reviews.models';
import { GeneratedLetter } from '../letters/letter.models';
import { HrTicket, TICKET_CATEGORIES, TICKET_PRIORITIES } from '../hr-tickets/hr-tickets.models';
import { Survey, SurveyDetail } from '../surveys/survey.models';
import { SurveyService } from '../surveys/survey.service';
import { EssService } from './ess.service';

type EssTab =
  | 'profile'
  | 'documents'
  | 'attendance'
  | 'roster'
  | 'leave'
  | 'overtime'
  | 'payslips'
  | 'benefits'
  | 'loans'
  | 'expenses'
  | 'training'
  | 'credentials'
  | 'goals'
  | 'performance'
  | 'letters'
  | 'surveys'
  | 'tickets';

const TABS: { id: EssTab; label: string }[] = [
  { id: 'profile', label: 'My Profile' },
  { id: 'documents', label: 'Documents & Contracts' },
  { id: 'attendance', label: 'Attendance' },
  { id: 'roster', label: 'Roster & Shifts' },
  { id: 'leave', label: 'Leave' },
  { id: 'overtime', label: 'Overtime' },
  { id: 'payslips', label: 'Payslips' },
  { id: 'benefits', label: 'Benefits & Dependents' },
  { id: 'loans', label: 'Loans' },
  { id: 'expenses', label: 'Expense Claims' },
  { id: 'training', label: 'Training' },
  { id: 'credentials', label: 'Credentials' },
  { id: 'goals', label: 'Goals' },
  { id: 'performance', label: 'Performance Reviews' },
  { id: 'letters', label: 'Letters' },
  { id: 'surveys', label: 'My Surveys' },
  { id: 'tickets', label: 'My Tickets' },
];

/** Local option lists: `value` in each matches the corresponding GreenLand.Domain.Entities.Hr enum's int exactly (verified against source). */
const CORRECTION_STATUSES = [
  { value: 1, label: 'Pending' },
  { value: 2, label: 'Applied' },
  { value: 3, label: 'Rejected' },
];
const LEAVE_REQUEST_STATUSES = [
  { value: 1, label: 'Draft' },
  { value: 2, label: 'Pending' },
  { value: 3, label: 'Approved' },
  { value: 4, label: 'Rejected' },
  { value: 5, label: 'Cancelled' },
];
const LOAN_STATUSES = [
  { value: 0, label: 'PendingApproval' },
  { value: 1, label: 'Approved' },
  { value: 2, label: 'Active' },
  { value: 3, label: 'Completed' },
  { value: 4, label: 'Rejected' },
  { value: 5, label: 'Cancelled' },
];
const EXPENSE_CLAIM_STATUSES = [
  { value: 0, label: 'Draft' },
  { value: 1, label: 'Pending' },
  { value: 2, label: 'Approved' },
  { value: 3, label: 'Rejected' },
  { value: 4, label: 'Cancelled' },
];
const TRAINING_ENROLLMENT_STATUSES = [
  { value: 0, label: 'Enrolled' },
  { value: 1, label: 'Completed' },
  { value: 2, label: 'Failed' },
  { value: 3, label: 'NoShow' },
  { value: 4, label: 'Cancelled' },
];
const TICKET_STATUS_OPTIONS = [
  { value: 1, label: 'Open' },
  { value: 2, label: 'Assigned' },
  { value: 3, label: 'InProgress' },
  { value: 4, label: 'Escalated' },
  { value: 5, label: 'Resolved' },
  { value: 6, label: 'Closed' },
];

@Component({
  selector: 'his-hr-ess-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>My Self-Service</h1>

        @if (notLinked()) {
          <p class="master-data-page__empty">
            Your account is not yet linked to an employee record, so self-service isn't available. Contact HR to
            get your account linked.
          </p>
        }

        @if (!notLinked()) {
        <div class="master-data-page__tabs" role="tablist" style="flex-wrap: wrap;">
          @for (tab of tabs; track tab.id) {
            <button
              type="button"
              role="tab"
              class="master-data-page__tab"
              [class.master-data-page__tab--active]="activeTab() === tab.id"
              [attr.aria-selected]="activeTab() === tab.id"
              (click)="setTab(tab.id)"
            >
              {{ tab.label }}
            </button>
          }
        </div>

        <!-- Profile -->
        @if (activeTab() === 'profile') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Identity</h2>
              @if (profile(); as p) {
                <p>{{ p.employeeNumber }} — {{ p.fullName }}</p>
                <p class="master-data-page__empty">
                  {{ p.currentPositionCode }} · {{ p.currentJobName }} · {{ p.employmentStatus }} · FTE {{ p.fte }}
                </p>
                <p class="master-data-page__empty">Manager: {{ p.currentManagerName ?? '—' }} · Hired {{ p.hireDate }}</p>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Contact Information</h2>
              <form (ngSubmit)="saveContact()" class="master-data-page__form">
                <div class="employee-detail__row">
                  <gl-input label="Phone" [(ngModel)]="contactPhone" [ngModelOptions]="{ standalone: true }" />
                  <gl-input label="Mobile" [(ngModel)]="contactMobile" [ngModelOptions]="{ standalone: true }" />
                </div>
                <div class="employee-detail__row">
                  <gl-input label="Personal Email" type="email" [(ngModel)]="contactPersonalEmail" [ngModelOptions]="{ standalone: true }" />
                  <gl-input label="Work Email" type="email" [(ngModel)]="contactWorkEmail" [ngModelOptions]="{ standalone: true }" />
                </div>
                <div class="employee-detail__row">
                  <gl-input label="Address" [(ngModel)]="contactAddressLine" [ngModelOptions]="{ standalone: true }" />
                  <gl-input label="City" [(ngModel)]="contactCity" [ngModelOptions]="{ standalone: true }" />
                </div>
                <gl-input label="Country" [(ngModel)]="contactCountry" [ngModelOptions]="{ standalone: true }" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="savingContact()" (pressed)="saveContact()">Save Contact Info</gl-button>
                </div>
              </form>
            </section>
          </div>
        }

        <!-- Documents & Contracts -->
        @if (activeTab() === 'documents') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">My Documents</h2>
              <label class="master-data-page__field">
                Type
                <select class="master-data-page__select" [ngModel]="docTypeFilter()" (ngModelChange)="onDocTypeFilterChange($event)">
                  <option [ngValue]="null">All types</option>
                  @for (t of documentTypes; track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>
              @if (documents().length === 0) {
                <p class="master-data-page__empty">No documents on file.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Type</th><th>Number</th><th>Expiry</th><th>Verification</th></tr></thead>
                    <tbody>
                      @for (d of documents(); track d.id) {
                        <tr><td>{{ d.documentType }}</td><td>{{ d.documentNumber ?? '—' }}</td><td>{{ d.expiryDate ?? '—' }}</td><td>{{ d.verificationStatus }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
              @if (docTotalCount() > 0) {
                <div style="display:flex; align-items:center; gap: var(--gl-space-3);">
                  <gl-button variant="secondary" [disabled]="docPageNumber() === 1" (pressed)="pageDocs(-1)">Previous</gl-button>
                  <span>Page {{ docPageNumber() }} of {{ docTotalPages() }}</span>
                  <gl-button variant="secondary" [disabled]="docPageNumber() >= docTotalPages()" (pressed)="pageDocs(1)">Next</gl-button>
                </div>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">My Contracts</h2>
              @if (contracts().length === 0) {
                <p class="master-data-page__empty">No contracts on file.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Number</th><th>Type</th><th>Start</th><th>End</th><th>Status</th></tr></thead>
                    <tbody>
                      @for (c of contracts(); track c.id) {
                        <tr><td class="master-data-page__code">{{ c.contractNumber }}</td><td>{{ c.contractType }}</td><td>{{ c.startDate }}</td><td>{{ c.endDate ?? '—' }}</td><td>{{ c.status }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Attendance -->
        @if (activeTab() === 'attendance') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">My Attendance</h2>
              <div class="eval-page__row">
                <gl-input label="From" [(ngModel)]="attDateFrom" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                <gl-input label="To" [(ngModel)]="attDateTo" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
              </div>
              <label class="master-data-page__toggle">
                <input type="checkbox" [(ngModel)]="attExceptionsOnly" [ngModelOptions]="{ standalone: true }" />
                Exceptions only
              </label>
              <div class="master-data-page__form-actions">
                <gl-button [disabled]="!attDateFrom || !attDateTo" (pressed)="loadAttendance()">Load</gl-button>
              </div>
              @if (attendance().length === 0) {
                <p class="master-data-page__empty">No attendance records for this range.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Date</th><th>Shift</th><th>Check In</th><th>Check Out</th><th>Worked (min)</th><th>Late (min)</th></tr></thead>
                    <tbody>
                      @for (a of attendance(); track a.id) {
                        <tr><td>{{ a.attendanceDate }}</td><td>{{ a.shiftName ?? '—' }}</td><td>{{ a.checkInAt ?? '—' }}</td><td>{{ a.checkOutAt ?? '—' }}</td><td>{{ a.workingMinutes }}</td><td>{{ a.lateMinutes }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Submit Attendance Correction</h2>
              <form (ngSubmit)="submitCorrection()" class="master-data-page__form">
                <gl-input label="Attendance Date" [(ngModel)]="correctionDate" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                <label class="master-data-page__field">
                  Adjustment Type
                  <select class="master-data-page__select" [(ngModel)]="correctionType" [ngModelOptions]="{ standalone: true }">
                    @for (t of adjustmentTypes; track t.value) { <option [ngValue]="t.value">{{ t.label }}</option> }
                  </select>
                </label>
                <gl-input label="Requested Check-In (UTC)" [(ngModel)]="correctionCheckIn" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DDTHH:mm:ssZ (optional)" />
                <gl-input label="Requested Check-Out (UTC)" [(ngModel)]="correctionCheckOut" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DDTHH:mm:ssZ (optional)" />
                <gl-input label="Reason" [(ngModel)]="correctionReason" [ngModelOptions]="{ standalone: true }" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingCorrection()" [disabled]="!correctionDate || !correctionReason" (pressed)="submitCorrection()">
                    Submit Correction
                  </gl-button>
                </div>
              </form>

              <h2 class="master-data-page__card-title">My Corrections</h2>
              <label class="master-data-page__field">
                Status
                <select class="master-data-page__select" [ngModel]="correctionStatusFilter()" (ngModelChange)="onCorrectionStatusChange($event)">
                  <option [ngValue]="null">All statuses</option>
                  @for (s of correctionStatuses; track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                </select>
              </label>
              @if (corrections().length === 0) {
                <p class="master-data-page__empty">No correction requests.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Date</th><th>Type</th><th>Status</th></tr></thead>
                    <tbody>
                      @for (c of corrections(); track c.id) {
                        <tr><td>{{ c.attendanceDate }}</td><td>{{ c.adjustmentType }}</td><td>{{ c.status }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Roster & Shifts -->
        @if (activeTab() === 'roster') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Roster Period</h2>
              <label class="master-data-page__field">
                Period
                <select class="master-data-page__select" [ngModel]="selectedPeriodId()" (ngModelChange)="onPeriodChange($event)">
                  <option [ngValue]="null">Select period...</option>
                  @for (p of rosterPeriods(); track p.id) {
                    <option [ngValue]="p.id">{{ p.periodStart }} → {{ p.periodEnd }} ({{ p.status }})</option>
                  }
                </select>
              </label>

              <h2 class="master-data-page__card-title">My Shifts</h2>
              @if (myRosterEntries().length === 0) {
                <p class="master-data-page__empty">No shifts in this period.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Date</th><th>Shift</th><th>Notes</th></tr></thead>
                    <tbody>
                      @for (e of myRosterEntries(); track e.id) {
                        <tr><td>{{ e.entryDate }}</td><td>{{ e.shiftName }}</td><td>{{ e.notes ?? '—' }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }

              <h2 class="master-data-page__card-title">Open Shifts</h2>
              <gl-input label="Claim Reason" [(ngModel)]="claimReasonInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
              @if (openShifts().length === 0) {
                <p class="master-data-page__empty">No open shifts in this period.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Date</th><th>Shift</th><th></th></tr></thead>
                    <tbody>
                      @for (e of openShifts(); track e.id) {
                        <tr><td>{{ e.entryDate }}</td><td>{{ e.shiftName }}</td><td><gl-button variant="ghost" [loading]="claimingId() === e.id" (pressed)="claimShift(e)">Claim</gl-button></td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Request Shift Swap</h2>
              <form (ngSubmit)="createSwap()" class="master-data-page__form">
                <label class="master-data-page__field">
                  My Shift to Offer <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" [(ngModel)]="swapRequesterEntryId" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">Select one of my shifts...</option>
                    @for (e of myRosterEntries(); track e.id) {
                      <option [ngValue]="e.id">{{ e.entryDate }} — {{ e.shiftName }}</option>
                    }
                  </select>
                </label>
                <label class="master-data-page__field">
                  Target Colleague <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" [(ngModel)]="swapTargetEmployeeId" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">Select colleague...</option>
                    @for (e of employees(); track e.id) { <option [ngValue]="e.id">{{ e.fullName }}</option> }
                  </select>
                </label>
                <gl-input label="Colleague's Roster Entry ID" [(ngModel)]="swapTargetEntryId" [ngModelOptions]="{ standalone: true }" placeholder="GUID" />
                <gl-input label="Reason" [(ngModel)]="swapReason" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingSwap()" [disabled]="!swapRequesterEntryId || !swapTargetEmployeeId || !swapTargetEntryId" (pressed)="createSwap()">
                    Request Swap
                  </gl-button>
                </div>
              </form>

              <h2 class="master-data-page__card-title">My Shift Swap Requests</h2>
              @if (shiftSwapRequests().length === 0) {
                <p class="master-data-page__empty">No shift swap requests.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Type</th><th>My Shift</th><th>Target</th><th>Status</th><th></th></tr></thead>
                    <tbody>
                      @for (r of shiftSwapRequests(); track r.id) {
                        <tr>
                          <td>{{ r.type }}</td>
                          <td>{{ r.requesterEntryDate }} — {{ r.requesterShiftName }}</td>
                          <td>{{ r.targetEmployeeName }}</td>
                          <td>{{ r.status }}</td>
                          <td>
                            @if (r.status === 'Pending') {
                              <gl-button variant="ghost" (pressed)="cancelSwap(r)">Cancel</gl-button>
                            }
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Leave -->
        @if (activeTab() === 'leave') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Leave Balances</h2>
              @if (leaveBalances().length === 0) {
                <p class="master-data-page__empty">No leave balances found.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Leave Type</th><th>Year</th><th>Remaining</th></tr></thead>
                    <tbody>
                      @for (b of leaveBalances(); track b.id) {
                        <tr><td>{{ b.leaveTypeName }}</td><td>{{ b.policyYear }}</td><td>{{ b.remainingBalance }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }

              <h2 class="master-data-page__card-title">Request Leave</h2>
              <form (ngSubmit)="createLeaveRequest()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Leave Type <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" [(ngModel)]="leaveTypeId" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">Select leave type...</option>
                    @for (t of leaveTypes(); track t.id) { <option [ngValue]="t.id">{{ t.name }}</option> }
                  </select>
                </label>
                <div class="employee-detail__row">
                  <gl-input label="Start Date" [(ngModel)]="leaveStartDate" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                  <gl-input label="End Date" [(ngModel)]="leaveEndDate" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                </div>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [(ngModel)]="leaveIsHalfDay" [ngModelOptions]="{ standalone: true }" />
                  Half day
                </label>
                <gl-input label="Reason" [(ngModel)]="leaveReason" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingLeave()" [disabled]="!leaveTypeId || !leaveStartDate || !leaveEndDate" (pressed)="createLeaveRequest()">
                    Submit Request
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">My Leave Requests</h2>
                <label class="master-data-page__field">
                  Status
                  <select class="master-data-page__select" [ngModel]="leaveStatusFilter()" (ngModelChange)="onLeaveStatusChange($event)">
                    <option [ngValue]="null">All statuses</option>
                    @for (s of leaveRequestStatuses; track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                  </select>
                </label>
              </div>
              @if (leaveRequests().length === 0) {
                <p class="master-data-page__empty">No leave requests.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Type</th><th>From</th><th>To</th><th>Days</th><th>Status</th><th></th></tr></thead>
                    <tbody>
                      @for (r of leaveRequests(); track r.id) {
                        <tr>
                          <td>{{ r.leaveTypeName }}</td><td>{{ r.startDate }}</td><td>{{ r.endDate }}</td><td>{{ r.totalDays }}</td><td>{{ r.status }}</td>
                          <td>@if (r.status === 'Pending' || r.status === 'Draft') { <gl-button variant="ghost" (pressed)="cancelLeaveRequest(r)">Cancel</gl-button> }</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
              @if (leaveTotalCount() > 0) {
                <div style="display:flex; align-items:center; gap: var(--gl-space-3);">
                  <gl-button variant="secondary" [disabled]="leavePageNumber() === 1" (pressed)="pageLeave(-1)">Previous</gl-button>
                  <span>Page {{ leavePageNumber() }} of {{ leaveTotalPages() }}</span>
                  <gl-button variant="secondary" [disabled]="leavePageNumber() >= leaveTotalPages()" (pressed)="pageLeave(1)">Next</gl-button>
                </div>
              }
            </section>
          </div>
        }

        <!-- Overtime -->
        @if (activeTab() === 'overtime') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Request Overtime</h2>
              <form (ngSubmit)="createOvertime()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Type
                  <select class="master-data-page__select" [(ngModel)]="overtimeType" [ngModelOptions]="{ standalone: true }">
                    @for (t of overtimeTypes; track t.value) { <option [ngValue]="t.value">{{ t.label }}</option> }
                  </select>
                </label>
                <gl-input label="Overtime Date" [(ngModel)]="overtimeDate" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                <gl-input label="Requested Hours" type="number" [(ngModel)]="overtimeHours" [ngModelOptions]="{ standalone: true }" />
                <gl-input label="Reason" [(ngModel)]="overtimeReason" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingOvertime()" [disabled]="!overtimeDate || overtimeHours <= 0" (pressed)="createOvertime()">
                    Submit Request
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">My Overtime Requests</h2>
              @if (overtimeRequests().length === 0) {
                <p class="master-data-page__empty">No overtime requests.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Type</th><th>Date</th><th>Hours</th><th>Status</th></tr></thead>
                    <tbody>
                      @for (o of overtimeRequests(); track o.id) {
                        <tr><td>{{ o.type }}</td><td>{{ o.overtimeDate }}</td><td>{{ o.requestedHours }}</td><td>{{ o.status }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Payslips -->
        @if (activeTab() === 'payslips') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card" style="grid-column: 1 / -1;">
              <h2 class="master-data-page__card-title">My Payslips</h2>
              @if (payslips().length === 0) {
                <p class="master-data-page__empty">No payslips found.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Gross</th><th>Deductions</th><th>Net Pay</th><th>Status</th></tr></thead>
                    <tbody>
                      @for (p of payslips(); track p.id) {
                        <tr><td>{{ p.grossEarnings }}</td><td>{{ p.totalDeductions }}</td><td>{{ p.netPay }}</td><td>{{ p.status }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Benefits & Dependents -->
        @if (activeTab() === 'benefits') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">My Benefit Enrollments</h2>
              @if (benefits().length === 0) {
                <p class="master-data-page__empty">No benefit enrollments.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Plan</th><th>Effective From</th><th>Status</th></tr></thead>
                    <tbody>
                      @for (b of benefits(); track b.id) {
                        <tr><td>{{ b.benefitPlanName }}</td><td>{{ b.effectiveFrom }}</td><td>{{ b.status }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">My Dependents</h2>
              @if (dependents().length === 0) {
                <p class="master-data-page__empty">No dependents on file.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Name</th><th>Relationship</th><th>Date of Birth</th></tr></thead>
                    <tbody>
                      @for (d of dependents(); track d.id) {
                        <tr><td>{{ d.fullName }}</td><td>{{ d.relationship }}</td><td>{{ d.dateOfBirth ?? '—' }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Loans -->
        @if (activeTab() === 'loans') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card" style="grid-column: 1 / -1;">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">My Loans & Advances</h2>
                <label class="master-data-page__field">
                  Status
                  <select class="master-data-page__select" [ngModel]="loanStatusFilter()" (ngModelChange)="onLoanStatusChange($event)">
                    <option [ngValue]="null">All statuses</option>
                    @for (s of loanStatuses; track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                  </select>
                </label>
              </div>
              @if (loans().length === 0) {
                <p class="master-data-page__empty">No loans on file.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Type</th><th>Principal</th><th>Balance</th><th>Status</th></tr></thead>
                    <tbody>
                      @for (l of loans(); track l.id) {
                        <tr><td>{{ l.loanType }}</td><td>{{ l.principal }}</td><td>{{ l.balance }}</td><td>{{ l.status }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Expense Claims -->
        @if (activeTab() === 'expenses') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Expense Claim</h2>
              <form (ngSubmit)="createExpenseClaim()" class="master-data-page__form">
                <gl-input label="Currency" [(ngModel)]="expenseCurrency" [ngModelOptions]="{ standalone: true }" placeholder="e.g. USD" />
                <label class="master-data-page__field">
                  Cost Center (optional)
                  <select class="master-data-page__select" [(ngModel)]="expenseCostCenterId" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">— (none)</option>
                    @for (c of costCenters(); track c.id) { <option [ngValue]="c.id">{{ c.name }}</option> }
                  </select>
                </label>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingExpenseClaim()" [disabled]="!expenseCurrency" (pressed)="createExpenseClaim()">Create Claim</gl-button>
                </div>
              </form>

              <h2 class="master-data-page__card-title">Add Line to Claim</h2>
              <form (ngSubmit)="addExpenseLine()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Claim <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" [(ngModel)]="expenseLineClaimId" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">Select a draft claim...</option>
                    @for (c of draftExpenseClaims(); track c.id) { <option [ngValue]="c.id">{{ c.claimNumber }}</option> }
                  </select>
                </label>
                <label class="master-data-page__field">
                  Category
                  <select class="master-data-page__select" [(ngModel)]="expenseLineCategory" [ngModelOptions]="{ standalone: true }">
                    @for (c of expenseCategories; track c.value) { <option [ngValue]="c.value">{{ c.label }}</option> }
                  </select>
                </label>
                <gl-input label="Amount" type="number" [(ngModel)]="expenseLineAmount" [ngModelOptions]="{ standalone: true }" />
                <gl-input label="Currency" [(ngModel)]="expenseLineCurrency" [ngModelOptions]="{ standalone: true }" placeholder="e.g. USD" />
                <gl-input label="Description" [(ngModel)]="expenseLineDescription" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingExpenseLine()" [disabled]="!expenseLineClaimId || expenseLineAmount <= 0 || !expenseLineCurrency" (pressed)="addExpenseLine()">
                    Add Line
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">My Expense Claims</h2>
                <label class="master-data-page__field">
                  Status
                  <select class="master-data-page__select" [ngModel]="expenseStatusFilter()" (ngModelChange)="onExpenseStatusChange($event)">
                    <option [ngValue]="null">All statuses</option>
                    @for (s of expenseClaimStatuses; track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                  </select>
                </label>
              </div>
              @if (expenseClaims().length === 0) {
                <p class="master-data-page__empty">No expense claims.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Number</th><th>Total</th><th>Status</th><th></th></tr></thead>
                    <tbody>
                      @for (c of expenseClaims(); track c.id) {
                        <tr>
                          <td class="master-data-page__code">{{ c.claimNumber }}</td><td>{{ c.totalAmount }} {{ c.currency }}</td><td>{{ c.status }}</td>
                          <td>@if (c.status === 'Draft') { <gl-button variant="ghost" (pressed)="submitExpenseClaim(c)">Submit</gl-button> }</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
              @if (expenseTotalCount() > 0) {
                <div style="display:flex; align-items:center; gap: var(--gl-space-3);">
                  <gl-button variant="secondary" [disabled]="expensePageNumber() === 1" (pressed)="pageExpenses(-1)">Previous</gl-button>
                  <span>Page {{ expensePageNumber() }} of {{ expenseTotalPages() }}</span>
                  <gl-button variant="secondary" [disabled]="expensePageNumber() >= expenseTotalPages()" (pressed)="pageExpenses(1)">Next</gl-button>
                </div>
              }
            </section>
          </div>
        }

        <!-- Training -->
        @if (activeTab() === 'training') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card" style="grid-column: 1 / -1;">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">My Training</h2>
                <label class="master-data-page__field">
                  Status
                  <select class="master-data-page__select" [ngModel]="trainingStatusFilter()" (ngModelChange)="onTrainingStatusChange($event)">
                    <option [ngValue]="null">All statuses</option>
                    @for (s of trainingStatuses; track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                  </select>
                </label>
              </div>
              @if (trainingEnrollments().length === 0) {
                <p class="master-data-page__empty">No training enrollments.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Course</th><th>Enrolled</th><th>Completion</th><th>Score</th><th>Status</th></tr></thead>
                    <tbody>
                      @for (t of trainingEnrollments(); track t.id) {
                        <tr><td>{{ t.courseName }}</td><td>{{ t.enrolledAt.substring(0, 10) }}</td><td>{{ t.completionDate ?? '—' }}</td><td>{{ t.score ?? '—' }}</td><td>{{ t.status }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Credentials -->
        @if (activeTab() === 'credentials') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card" style="grid-column: 1 / -1;">
              <h2 class="master-data-page__card-title">My Credentials</h2>
              @if (credentials().length === 0) {
                <p class="master-data-page__empty">No credentials on file.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Category</th><th>Number</th><th>Issuing Authority</th><th>Expiry</th><th>Status</th></tr></thead>
                    <tbody>
                      @for (c of credentials(); track c.id) {
                        <tr><td>{{ c.category }}</td><td>{{ c.credentialNumber }}</td><td>{{ c.issuingAuthority }}</td><td>{{ c.expiryDate ?? '—' }}</td><td>{{ c.status }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Goals -->
        @if (activeTab() === 'goals') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card" style="grid-column: 1 / -1;">
              <h2 class="master-data-page__card-title">My Goals</h2>
              @if (goals().length === 0) {
                <p class="master-data-page__empty">No goals assigned.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Description</th><th>Due</th><th>Progress</th><th>Status</th></tr></thead>
                    <tbody>
                      @for (g of goals(); track g.id) {
                        <tr><td>{{ g.description }}</td><td>{{ g.dueDate }}</td><td>{{ g.progressPercent }}%</td><td>{{ g.status }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Performance Reviews -->
        @if (activeTab() === 'performance') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card" style="grid-column: 1 / -1;">
              <h2 class="master-data-page__card-title">My Performance Reviews</h2>
              @if (performanceReviews().length === 0) {
                <p class="master-data-page__empty">No performance reviews.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Cycle</th><th>Type</th><th>Reviewer</th><th>Overall Score</th><th>Status</th></tr></thead>
                    <tbody>
                      @for (r of performanceReviews(); track r.id) {
                        <tr><td>{{ r.cycleName }}</td><td>{{ r.reviewType }}</td><td>{{ r.reviewerName }}</td><td>{{ r.overallScore ?? '—' }}</td><td>{{ r.status }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Letters -->
        @if (activeTab() === 'letters') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card" style="grid-column: 1 / -1;">
              <h2 class="master-data-page__card-title">My Letters</h2>
              @if (letters().length === 0) {
                <p class="master-data-page__empty">No letters generated yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Number</th><th>Type</th><th>Generated</th></tr></thead>
                    <tbody>
                      @for (l of letters(); track l.id) {
                        <tr><td class="master-data-page__code">{{ l.letterNumber }}</td><td>{{ l.letterType }}</td><td>{{ l.createdAt.substring(0, 10) }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- My Surveys -->
        @if (activeTab() === 'surveys') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card" style="grid-column: 1 / -1;">
              <h2 class="master-data-page__card-title">Surveys Open for Response</h2>
              @if (activeSurveys().length === 0) {
                <p class="master-data-page__empty">No surveys are currently open for you to respond to.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Title</th><th>Type</th><th>Anonymous</th><th>Closes</th><th></th></tr></thead>
                    <tbody>
                      @for (s of activeSurveys(); track s.id) {
                        <tr>
                          <td>{{ s.title }}</td>
                          <td>{{ s.surveyType }}</td>
                          <td>{{ s.isAnonymous ? 'Yes' : 'No' }}</td>
                          <td>{{ s.closesAt ? s.closesAt.substring(0, 10) : '—' }}</td>
                          <td><gl-button variant="ghost" (pressed)="selectSurvey(s)">Respond</gl-button></td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }

              @if (loadingSurveyDetail()) {
                <p class="master-data-page__empty">Loading survey questions...</p>
              }

              @if (surveyDetailUnavailable()) {
                <p class="master-data-page__empty">
                  This survey's questions couldn't be loaded for your account right now. Contact HR if this keeps happening.
                </p>
              }

              @if (selectedSurvey(); as sd) {
                <h2 class="master-data-page__card-title">{{ sd.survey.title }}</h2>
                <form (ngSubmit)="submitSurveyResponse()" class="master-data-page__form">
                  @for (q of sd.questions; track q.id) {
                    @if (q.questionType === 'Rating1To5') {
                      <label class="master-data-page__field">
                        {{ q.text }}
                        <select
                          class="master-data-page__select"
                          [ngModel]="getSurveyAnswer(q.id)"
                          [ngModelOptions]="{ standalone: true }"
                          (ngModelChange)="setSurveyAnswer(q.id, $event)"
                        >
                          <option [ngValue]="null">Select a rating...</option>
                          @for (n of ratingOptions; track n) {
                            <option [ngValue]="n">{{ n }}</option>
                          }
                        </select>
                      </label>
                    } @else if (q.questionType === 'YesNo') {
                      <label class="master-data-page__field">
                        {{ q.text }}
                        <select
                          class="master-data-page__select"
                          [ngModel]="getSurveyAnswer(q.id)"
                          [ngModelOptions]="{ standalone: true }"
                          (ngModelChange)="setSurveyAnswer(q.id, $event)"
                        >
                          <option [ngValue]="null">Select...</option>
                          <option [ngValue]="'Yes'">Yes</option>
                          <option [ngValue]="'No'">No</option>
                        </select>
                      </label>
                    } @else {
                      <gl-input
                        [label]="q.text"
                        [ngModel]="getSurveyAnswer(q.id)"
                        [ngModelOptions]="{ standalone: true }"
                        (ngModelChange)="setSurveyAnswer(q.id, $event)"
                      />
                    }
                  }
                  <div class="master-data-page__form-actions" style="gap: var(--gl-space-3);">
                    <gl-button type="button" variant="secondary" (pressed)="cancelSurveyResponse()">Cancel</gl-button>
                    <gl-button [loading]="submittingSurveyResponse()" [disabled]="!canSubmitSurveyResponse()" (pressed)="submitSurveyResponse()">
                      Submit Response
                    </gl-button>
                  </div>
                </form>
              }
            </section>
          </div>
        }

        <!-- Tickets -->
        @if (activeTab() === 'tickets') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Submit a Ticket</h2>
              <form (ngSubmit)="submitTicket()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Category
                  <select class="master-data-page__select" [(ngModel)]="ticketCategory" [ngModelOptions]="{ standalone: true }">
                    @for (c of ticketCategories; track c.value) { <option [ngValue]="c.value">{{ c.label }}</option> }
                  </select>
                </label>
                <label class="master-data-page__field">
                  Priority
                  <select class="master-data-page__select" [(ngModel)]="ticketPriority" [ngModelOptions]="{ standalone: true }">
                    @for (p of ticketPriorities; track p.value) { <option [ngValue]="p.value">{{ p.label }}</option> }
                  </select>
                </label>
                <gl-input label="Subject" [(ngModel)]="ticketSubject" [ngModelOptions]="{ standalone: true }" />
                <gl-input label="Description" [(ngModel)]="ticketDescription" [ngModelOptions]="{ standalone: true }" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingTicket()" [disabled]="!ticketSubject || !ticketDescription" (pressed)="submitTicket()">
                    Submit Ticket
                  </gl-button>
                </div>
              </form>

              @if (selectedTicket(); as t) {
                <h2 class="master-data-page__card-title">{{ t.ticketNumber }} — {{ t.status }}</h2>
                <p class="master-data-page__empty">{{ t.category }} · {{ t.priority }} · Due {{ t.dueBy }}</p>
                <p>{{ t.description }}</p>
                @if (t.resolutionNotes) { <p>Resolution: {{ t.resolutionNotes }}</p> }
                <form (ngSubmit)="addTicketComment(t)" class="master-data-page__form">
                  <gl-input label="Add a comment" [(ngModel)]="newTicketCommentInput" [ngModelOptions]="{ standalone: true }" />
                  <div class="master-data-page__form-actions">
                    <gl-button [loading]="addingTicketComment()" [disabled]="!newTicketCommentInput" (pressed)="addTicketComment(t)">Add Comment</gl-button>
                  </div>
                </form>
              }
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">My Tickets</h2>
                <label class="master-data-page__field">
                  Status
                  <select class="master-data-page__select" [ngModel]="ticketStatusFilter()" (ngModelChange)="onTicketStatusChange($event)">
                    <option [ngValue]="null">All statuses</option>
                    @for (s of ticketStatuses; track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                  </select>
                </label>
              </div>
              @if (tickets().length === 0) {
                <p class="master-data-page__empty">No tickets submitted yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Number</th><th>Subject</th><th>Status</th></tr></thead>
                    <tbody>
                      @for (t of tickets(); track t.id) {
                        <tr (click)="openTicket(t)" class="master-data-page__row">
                          <td class="master-data-page__code">{{ t.ticketNumber }}</td><td>{{ t.subject }}</td><td>{{ t.status }}</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
              @if (ticketTotalCount() > 0) {
                <div style="display:flex; align-items:center; gap: var(--gl-space-3);">
                  <gl-button variant="secondary" [disabled]="ticketPageNumber() === 1" (pressed)="pageTickets(-1)">Previous</gl-button>
                  <span>Page {{ ticketPageNumber() }} of {{ ticketTotalPages() }}</span>
                  <gl-button variant="secondary" [disabled]="ticketPageNumber() >= ticketTotalPages()" (pressed)="pageTickets(1)">Next</gl-button>
                </div>
              }
            </section>
          </div>
        }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class EssPage {
  private readonly essService = inject(EssService);
  private readonly surveyService = inject(SurveyService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);

  protected readonly tabs = TABS;
  protected readonly activeTab = signal<EssTab>('profile');
  private readonly loadedTabs = new Set<EssTab>();

  protected readonly documentTypes = DOCUMENT_TYPES;
  protected readonly adjustmentTypes = ADJUSTMENT_TYPES;
  protected readonly correctionStatuses = CORRECTION_STATUSES;
  protected readonly leaveRequestStatuses = LEAVE_REQUEST_STATUSES;
  protected readonly overtimeTypes = OVERTIME_TYPES;
  protected readonly loanStatuses = LOAN_STATUSES;
  protected readonly expenseCategories = EXPENSE_CATEGORIES;
  protected readonly expenseClaimStatuses = EXPENSE_CLAIM_STATUSES;
  protected readonly trainingStatuses = TRAINING_ENROLLMENT_STATUSES;
  protected readonly ticketCategories = TICKET_CATEGORIES;
  protected readonly ticketPriorities = TICKET_PRIORITIES;
  protected readonly ticketStatuses = TICKET_STATUS_OPTIONS;

  protected readonly employees = signal<Employee[]>([]);

  // Profile
  protected readonly profile = signal<Employee | null>(null);
  protected readonly notLinked = signal(false);
  protected readonly savingContact = signal(false);
  protected contactPhone = '';
  protected contactMobile = '';
  protected contactPersonalEmail = '';
  protected contactWorkEmail = '';
  protected contactAddressLine = '';
  protected contactCity = '';
  protected contactCountry = '';

  // Documents & Contracts
  protected readonly documents = signal<EmployeeDocument[]>([]);
  protected readonly docTypeFilter = signal<number | null>(null);
  protected readonly docPageNumber = signal(1);
  protected readonly docTotalPages = signal(1);
  protected readonly docTotalCount = signal(0);
  protected readonly contracts = signal<Contract[]>([]);

  // Attendance
  protected readonly attendance = signal<AttendanceRecord[]>([]);
  protected attDateFrom = '';
  protected attDateTo = '';
  protected attExceptionsOnly = false;
  protected readonly corrections = signal<AttendanceAdjustmentRequest[]>([]);
  protected readonly correctionStatusFilter = signal<number | null>(null);
  protected readonly submittingCorrection = signal(false);
  protected correctionDate = '';
  protected correctionType = 1;
  protected correctionCheckIn = '';
  protected correctionCheckOut = '';
  protected correctionReason = '';

  // Roster & Shifts
  protected readonly rosterPeriods = signal<RosterPeriod[]>([]);
  protected readonly selectedPeriodId = signal<string | null>(null);
  protected readonly myRosterEntries = signal<RosterEntry[]>([]);
  protected readonly openShifts = signal<RosterEntry[]>([]);
  protected readonly claimingId = signal<string | null>(null);
  protected claimReasonInput = '';
  protected readonly shiftSwapRequests = signal<ShiftSwapRequest[]>([]);
  protected readonly submittingSwap = signal(false);
  protected swapRequesterEntryId: string | null = null;
  protected swapTargetEmployeeId: string | null = null;
  protected swapTargetEntryId = '';
  protected swapReason = '';

  // Leave
  protected readonly leaveTypes = signal<LeaveType[]>([]);
  protected readonly leaveBalances = signal<LeaveBalance[]>([]);
  protected readonly leaveRequests = signal<LeaveRequest[]>([]);
  protected readonly leaveStatusFilter = signal<number | null>(null);
  protected readonly leavePageNumber = signal(1);
  protected readonly leaveTotalPages = signal(1);
  protected readonly leaveTotalCount = signal(0);
  protected readonly submittingLeave = signal(false);
  protected leaveTypeId: string | null = null;
  protected leaveStartDate = '';
  protected leaveEndDate = '';
  protected leaveIsHalfDay = false;
  protected leaveReason = '';

  // Overtime
  protected readonly overtimeRequests = signal<OvertimeRequest[]>([]);
  protected readonly submittingOvertime = signal(false);
  protected overtimeType = 1;
  protected overtimeDate = '';
  protected overtimeHours = 0;
  protected overtimeReason = '';

  // Payslips
  protected readonly payslips = signal<Payslip[]>([]);

  // Benefits & Dependents
  protected readonly benefits = signal<BenefitEnrollment[]>([]);
  protected readonly dependents = signal<EmployeeDependent[]>([]);

  // Loans
  protected readonly loans = signal<EmployeeLoan[]>([]);
  protected readonly loanStatusFilter = signal<number | null>(null);

  // Expense Claims
  protected readonly expenseClaims = signal<ExpenseClaim[]>([]);
  protected readonly draftExpenseClaims = signal<ExpenseClaim[]>([]);
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly expenseStatusFilter = signal<number | null>(null);
  protected readonly expensePageNumber = signal(1);
  protected readonly expenseTotalPages = signal(1);
  protected readonly expenseTotalCount = signal(0);
  protected readonly submittingExpenseClaim = signal(false);
  protected readonly addingExpenseLine = signal(false);
  protected expenseCurrency = 'USD';
  protected expenseCostCenterId: string | null = null;
  protected expenseLineClaimId: string | null = null;
  protected expenseLineCategory = 0;
  protected expenseLineAmount = 0;
  protected expenseLineCurrency = 'USD';
  protected expenseLineDescription = '';

  // Training / Credentials / Goals / Performance / Letters
  protected readonly trainingEnrollments = signal<TrainingEnrollment[]>([]);
  protected readonly trainingStatusFilter = signal<number | null>(null);
  protected readonly credentials = signal<Credential[]>([]);
  protected readonly goals = signal<PerformanceGoal[]>([]);
  protected readonly performanceReviews = signal<PerformanceReview[]>([]);
  protected readonly letters = signal<GeneratedLetter[]>([]);

  // My Surveys
  protected readonly ratingOptions = [1, 2, 3, 4, 5];
  protected readonly activeSurveys = signal<Survey[]>([]);
  protected readonly selectedSurvey = signal<SurveyDetail | null>(null);
  protected readonly loadingSurveyDetail = signal(false);
  protected readonly surveyDetailUnavailable = signal(false);
  protected readonly submittingSurveyResponse = signal(false);
  private surveyAnswerValues: Record<string, string | number | null> = {};

  // Tickets
  protected readonly tickets = signal<HrTicket[]>([]);
  protected readonly selectedTicket = signal<HrTicket | null>(null);
  protected readonly ticketStatusFilter = signal<number | null>(null);
  protected readonly ticketPageNumber = signal(1);
  protected readonly ticketTotalPages = signal(1);
  protected readonly ticketTotalCount = signal(0);
  protected readonly submittingTicket = signal(false);
  protected readonly addingTicketComment = signal(false);
  protected ticketCategory = 11;
  protected ticketPriority = 2;
  protected ticketSubject = '';
  protected ticketDescription = '';
  protected newTicketCommentInput = '';

  constructor() {
    this.loadProfile();
  }

  protected setTab(tab: EssTab): void {
    this.activeTab.set(tab);

    if (this.loadedTabs.has(tab)) {
      return;
    }

    this.loadedTabs.add(tab);

    switch (tab) {
      case 'documents':
        this.loadDocuments();
        this.essService.listContracts(1, 50).subscribe((page) => this.contracts.set([...page.items]));
        break;
      case 'attendance': {
        const today = new Date().toISOString().substring(0, 10);
        const monthAgo = new Date(Date.now() - 30 * 24 * 60 * 60 * 1000).toISOString().substring(0, 10);
        this.attDateFrom = monthAgo;
        this.attDateTo = today;
        this.loadAttendance();
        this.loadCorrections();
        break;
      }
      case 'roster':
        this.essService.listRosterPeriods().subscribe((periods) => this.rosterPeriods.set([...periods]));
        this.loadShiftSwapRequests();
        // Colleague picker for shift swap -- best-effort: an ordinary employee may not hold
        // hr:employees:read, in which case the picker is just left empty rather than failing the tab.
        this.employeeService.list(null, null, null, false, 1, 200).subscribe({
          next: (page) => this.employees.set([...page.items]),
          error: () => this.employees.set([]),
        });
        break;
      case 'leave':
        this.essService.listLeaveTypes().subscribe((types) => this.leaveTypes.set([...types]));
        this.essService.listMyLeaveBalances(null, null).subscribe((balances) => this.leaveBalances.set([...balances]));
        this.loadLeaveRequests();
        break;
      case 'overtime':
        this.essService.listMyOvertimeRequests(null).subscribe((requests) => this.overtimeRequests.set([...requests]));
        break;
      case 'payslips':
        this.essService.listMyPayslips(null).subscribe((payslips) => this.payslips.set([...payslips]));
        break;
      case 'benefits':
        this.essService.listMyBenefits(1, 50).subscribe((page) => this.benefits.set([...page.items]));
        this.essService.listMyDependents().subscribe((dependents) => this.dependents.set([...dependents]));
        break;
      case 'loans':
        this.loadLoans();
        break;
      case 'expenses':
        this.essService.listCostCenters().subscribe((page) => this.costCenters.set([...page.items]));
        this.loadExpenseClaims();
        break;
      case 'training':
        this.loadTraining();
        break;
      case 'credentials':
        this.essService.listMyCredentials(1, 50).subscribe((page) => this.credentials.set([...page.items]));
        break;
      case 'goals':
        this.essService.listMyGoals(null, null, 1, 50).subscribe((page) => this.goals.set([...page.items]));
        break;
      case 'performance':
        this.essService.listMyPerformanceReviews(null, null, 1, 50).subscribe((page) => this.performanceReviews.set([...page.items]));
        break;
      case 'letters':
        this.essService.listMyLetters(1, 50).subscribe((page) => this.letters.set([...page.items]));
        break;
      case 'surveys':
        this.essService.listActiveSurveys(1, 50).subscribe((page) => this.activeSurveys.set([...page.items]));
        break;
      case 'tickets':
        this.loadTickets();
        break;
    }
  }

  // ---- Profile ----

  private loadProfile(): void {
    this.essService.getProfile().subscribe({
      next: (p) => {
        this.profile.set(p);
        this.contactPhone = p.phoneNumber ?? '';
        this.contactMobile = p.mobileNumber ?? '';
        this.contactPersonalEmail = p.personalEmail ?? '';
        this.contactWorkEmail = p.workEmail ?? '';
        this.contactAddressLine = p.addressLine ?? '';
        this.contactCity = p.city ?? '';
        this.contactCountry = p.country ?? '';
      },
      error: (err) => {
        if (err?.title === 'Ess.NoLinkedEmployee') {
          this.notLinked.set(true);
          return;
        }

        this.toastService.error('Failed to load your profile.');
      },
    });
  }

  protected saveContact(): void {
    this.savingContact.set(true);

    this.essService
      .updateContactInfo({
        phoneNumber: this.contactPhone || null,
        mobileNumber: this.contactMobile || null,
        personalEmail: this.contactPersonalEmail || null,
        workEmail: this.contactWorkEmail || null,
        addressLine: this.contactAddressLine || null,
        city: this.contactCity || null,
        country: this.contactCountry || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Contact information updated.');
          this.savingContact.set(false);
        },
        error: () => {
          this.toastService.error('Failed to update contact information.');
          this.savingContact.set(false);
        },
      });
  }

  // ---- Documents & Contracts ----

  protected onDocTypeFilterChange(value: number | null): void {
    this.docTypeFilter.set(value);
    this.docPageNumber.set(1);
    this.loadDocuments();
  }

  protected pageDocs(delta: number): void {
    this.docPageNumber.update((p) => p + delta);
    this.loadDocuments();
  }

  private loadDocuments(): void {
    this.essService.listDocuments(this.docTypeFilter(), this.docPageNumber(), 20).subscribe((page) => {
      this.documents.set([...page.items]);
      this.docTotalCount.set(page.totalCount);
      this.docTotalPages.set(Math.max(page.totalPages, 1));
    });
  }

  // ---- Attendance ----

  protected loadAttendance(): void {
    if (!this.attDateFrom || !this.attDateTo) {
      return;
    }

    this.essService.listAttendance(this.attDateFrom, this.attDateTo, this.attExceptionsOnly).subscribe((records) => this.attendance.set([...records]));
  }

  protected onCorrectionStatusChange(value: number | null): void {
    this.correctionStatusFilter.set(value);
    this.loadCorrections();
  }

  private loadCorrections(): void {
    this.essService.listAttendanceCorrections(this.correctionStatusFilter(), 1, 50).subscribe((page) => this.corrections.set([...page.items]));
  }

  protected submitCorrection(): void {
    if (!this.correctionDate || !this.correctionReason) {
      return;
    }

    if (!this.correctionCheckIn && !this.correctionCheckOut) {
      this.toastService.error('Enter a requested check-in and/or check-out time.');
      return;
    }

    this.submittingCorrection.set(true);

    this.essService
      .submitAttendanceCorrection({
        attendanceDate: this.correctionDate,
        adjustmentType: this.correctionType,
        requestedCheckInAt: this.correctionCheckIn || null,
        requestedCheckOutAt: this.correctionCheckOut || null,
        reason: this.correctionReason,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Correction submitted.');
          this.correctionDate = '';
          this.correctionCheckIn = '';
          this.correctionCheckOut = '';
          this.correctionReason = '';
          this.submittingCorrection.set(false);
          this.loadCorrections();
        },
        error: () => {
          this.toastService.error('Failed to submit correction.');
          this.submittingCorrection.set(false);
        },
      });
  }

  // ---- Roster & Shifts ----

  protected onPeriodChange(periodId: string | null): void {
    this.selectedPeriodId.set(periodId);
    this.myRosterEntries.set([]);
    this.openShifts.set([]);

    if (periodId) {
      this.essService.listMyRosterEntries(periodId).subscribe((entries) => this.myRosterEntries.set([...entries]));
      this.essService.listOpenShifts(periodId).subscribe((entries) => this.openShifts.set([...entries]));
    }
  }

  protected claimShift(entry: RosterEntry): void {
    this.claimingId.set(entry.id);

    this.essService.claimOpenShift(entry.id, this.claimReasonInput || null).subscribe({
      next: () => {
        this.toastService.success('Shift claimed.');
        this.claimingId.set(null);
        this.onPeriodChange(this.selectedPeriodId());
      },
      error: () => {
        this.toastService.error('Failed to claim shift.');
        this.claimingId.set(null);
      },
    });
  }

  private loadShiftSwapRequests(): void {
    this.essService.listMyShiftSwapRequests(null).subscribe((requests) => this.shiftSwapRequests.set([...requests]));
  }

  protected createSwap(): void {
    if (!this.swapRequesterEntryId || !this.swapTargetEmployeeId || !this.swapTargetEntryId) {
      return;
    }

    this.submittingSwap.set(true);

    this.essService
      .createShiftSwapRequest({
        requesterEntryId: this.swapRequesterEntryId,
        targetEmployeeId: this.swapTargetEmployeeId,
        targetEntryId: this.swapTargetEntryId,
        reason: this.swapReason || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Swap request submitted.');
          this.swapRequesterEntryId = null;
          this.swapTargetEmployeeId = null;
          this.swapTargetEntryId = '';
          this.swapReason = '';
          this.submittingSwap.set(false);
          this.loadShiftSwapRequests();
        },
        error: () => {
          this.toastService.error('Failed to submit swap request.');
          this.submittingSwap.set(false);
        },
      });
  }

  protected cancelSwap(request: ShiftSwapRequest): void {
    this.essService.cancelMyShiftSwapRequest(request.id).subscribe({
      next: () => {
        this.toastService.success('Swap request cancelled.');
        this.loadShiftSwapRequests();
      },
      error: () => this.toastService.error('Failed to cancel swap request.'),
    });
  }

  // ---- Leave ----

  protected onLeaveStatusChange(value: number | null): void {
    this.leaveStatusFilter.set(value);
    this.leavePageNumber.set(1);
    this.loadLeaveRequests();
  }

  protected pageLeave(delta: number): void {
    this.leavePageNumber.update((p) => p + delta);
    this.loadLeaveRequests();
  }

  private loadLeaveRequests(): void {
    this.essService.listMyLeaveRequests(this.leaveStatusFilter(), this.leavePageNumber(), 20).subscribe((page) => {
      this.leaveRequests.set([...page.items]);
      this.leaveTotalCount.set(page.totalCount);
      this.leaveTotalPages.set(Math.max(page.totalPages, 1));
    });
  }

  protected createLeaveRequest(): void {
    if (!this.leaveTypeId || !this.leaveStartDate || !this.leaveEndDate) {
      return;
    }

    this.submittingLeave.set(true);

    this.essService
      .createLeaveRequest({
        leaveTypeId: this.leaveTypeId,
        startDate: this.leaveStartDate,
        endDate: this.leaveEndDate,
        isHalfDay: this.leaveIsHalfDay,
        reason: this.leaveReason || null,
        attachmentDocumentId: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Leave request submitted.');
          this.leaveTypeId = null;
          this.leaveStartDate = '';
          this.leaveEndDate = '';
          this.leaveIsHalfDay = false;
          this.leaveReason = '';
          this.submittingLeave.set(false);
          this.loadLeaveRequests();
          this.essService.listMyLeaveBalances(null, null).subscribe((balances) => this.leaveBalances.set([...balances]));
        },
        error: () => {
          this.toastService.error('Failed to submit leave request.');
          this.submittingLeave.set(false);
        },
      });
  }

  protected cancelLeaveRequest(request: LeaveRequest): void {
    this.essService.cancelLeaveRequest(request.id, null).subscribe({
      next: () => {
        this.toastService.success('Leave request cancelled.');
        this.loadLeaveRequests();
      },
      error: () => this.toastService.error('Failed to cancel leave request.'),
    });
  }

  // ---- Overtime ----

  protected createOvertime(): void {
    if (!this.overtimeDate || this.overtimeHours <= 0) {
      return;
    }

    this.submittingOvertime.set(true);

    this.essService
      .createOvertimeRequest({
        type: this.overtimeType,
        overtimeDate: this.overtimeDate,
        requestedHours: this.overtimeHours,
        reason: this.overtimeReason || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Overtime request submitted.');
          this.overtimeDate = '';
          this.overtimeHours = 0;
          this.overtimeReason = '';
          this.submittingOvertime.set(false);
          this.essService.listMyOvertimeRequests(null).subscribe((requests) => this.overtimeRequests.set([...requests]));
        },
        error: () => {
          this.toastService.error('Failed to submit overtime request.');
          this.submittingOvertime.set(false);
        },
      });
  }

  // ---- Loans ----

  protected onLoanStatusChange(value: number | null): void {
    this.loanStatusFilter.set(value);
    this.loadLoans();
  }

  private loadLoans(): void {
    this.essService.listMyLoans(this.loanStatusFilter(), 1, 50).subscribe((page) => this.loans.set([...page.items]));
  }

  // ---- Expense Claims ----

  protected onExpenseStatusChange(value: number | null): void {
    this.expenseStatusFilter.set(value);
    this.expensePageNumber.set(1);
    this.loadExpenseClaims();
  }

  protected pageExpenses(delta: number): void {
    this.expensePageNumber.update((p) => p + delta);
    this.loadExpenseClaims();
  }

  private loadExpenseClaims(): void {
    this.essService.listMyExpenseClaims(this.expenseStatusFilter(), this.expensePageNumber(), 20).subscribe((page) => {
      this.expenseClaims.set([...page.items]);
      this.expenseTotalCount.set(page.totalCount);
      this.expenseTotalPages.set(Math.max(page.totalPages, 1));
    });

    this.essService.listMyExpenseClaims(0, 1, 50).subscribe((page) => this.draftExpenseClaims.set([...page.items]));
  }

  protected createExpenseClaim(): void {
    if (!this.expenseCurrency) {
      return;
    }

    this.submittingExpenseClaim.set(true);

    this.essService.createExpenseClaim({ currency: this.expenseCurrency, costCenterId: this.expenseCostCenterId }).subscribe({
      next: () => {
        this.toastService.success('Expense claim created.');
        this.expenseCostCenterId = null;
        this.submittingExpenseClaim.set(false);
        this.loadExpenseClaims();
      },
      error: () => {
        this.toastService.error('Failed to create expense claim.');
        this.submittingExpenseClaim.set(false);
      },
    });
  }

  protected addExpenseLine(): void {
    if (!this.expenseLineClaimId || this.expenseLineAmount <= 0 || !this.expenseLineCurrency) {
      return;
    }

    this.addingExpenseLine.set(true);

    this.essService
      .addExpenseClaimLine(this.expenseLineClaimId, {
        category: this.expenseLineCategory,
        amount: this.expenseLineAmount,
        currency: this.expenseLineCurrency,
        description: this.expenseLineDescription || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Line added.');
          this.expenseLineAmount = 0;
          this.expenseLineDescription = '';
          this.addingExpenseLine.set(false);
          this.loadExpenseClaims();
        },
        error: () => {
          this.toastService.error('Failed to add line.');
          this.addingExpenseLine.set(false);
        },
      });
  }

  protected submitExpenseClaim(claim: ExpenseClaim): void {
    this.essService.submitExpenseClaim(claim.id).subscribe({
      next: () => {
        this.toastService.success('Expense claim submitted.');
        this.loadExpenseClaims();
      },
      error: () => this.toastService.error('Failed to submit expense claim.'),
    });
  }

  // ---- Training ----

  protected onTrainingStatusChange(value: number | null): void {
    this.trainingStatusFilter.set(value);
    this.loadTraining();
  }

  private loadTraining(): void {
    this.essService.listMyTraining(this.trainingStatusFilter(), 1, 50).subscribe((page) => this.trainingEnrollments.set([...page.items]));
  }

  // ---- My Surveys ----

  /** Fetches the survey's full question list for the response form. There's no dedicated ESS
   * "get one survey's questions" endpoint (only the active-surveys list and the response-submit
   * command) -- this best-effort call reuses the admin `GET /hr/surveys/{id}` the same way the Roster
   * tab's colleague picker best-effort reuses the admin employee list, degrading gracefully rather
   * than crashing if the logged-in account doesn't hold the admin `hr:surveys:read` permission. */
  protected selectSurvey(survey: Survey): void {
    this.selectedSurvey.set(null);
    this.surveyDetailUnavailable.set(false);
    this.surveyAnswerValues = {};
    this.loadingSurveyDetail.set(true);

    this.surveyService.getById(survey.id).subscribe({
      next: (detail) => {
        this.selectedSurvey.set(detail);
        this.loadingSurveyDetail.set(false);
      },
      error: () => {
        this.surveyDetailUnavailable.set(true);
        this.loadingSurveyDetail.set(false);
      },
    });
  }

  protected cancelSurveyResponse(): void {
    this.selectedSurvey.set(null);
    this.surveyDetailUnavailable.set(false);
    this.surveyAnswerValues = {};
  }

  protected getSurveyAnswer(questionId: string): string | number | null {
    return this.surveyAnswerValues[questionId] ?? null;
  }

  protected setSurveyAnswer(questionId: string, value: string | number | null): void {
    this.surveyAnswerValues = { ...this.surveyAnswerValues, [questionId]: value };
  }

  protected canSubmitSurveyResponse(): boolean {
    const detail = this.selectedSurvey();

    if (!detail || detail.questions.length === 0) {
      return false;
    }

    return detail.questions.every((q) => {
      const value = this.surveyAnswerValues[q.id];

      if (q.questionType === 'Rating1To5') {
        return typeof value === 'number' && value >= 1 && value <= 5;
      }

      if (q.questionType === 'YesNo') {
        return value === 'Yes' || value === 'No';
      }

      return typeof value === 'string' && value.trim().length > 0;
    });
  }

  protected submitSurveyResponse(): void {
    const detail = this.selectedSurvey();

    if (!detail || !this.canSubmitSurveyResponse()) {
      return;
    }

    this.submittingSurveyResponse.set(true);

    const answers = detail.questions.map((q) => {
      const value = this.surveyAnswerValues[q.id];

      return {
        surveyQuestionId: q.id,
        answerText: q.questionType === 'Rating1To5' ? null : (value as string),
        answerRating: q.questionType === 'Rating1To5' ? (value as number) : null,
      };
    });

    this.essService.submitSurveyResponse(detail.survey.id, { answers }).subscribe({
      next: () => {
        this.toastService.success('Response submitted. Thank you.');
        this.selectedSurvey.set(null);
        this.surveyAnswerValues = {};
        this.submittingSurveyResponse.set(false);
      },
      error: () => {
        this.toastService.error('Failed to submit your response.');
        this.submittingSurveyResponse.set(false);
      },
    });
  }

  // ---- Tickets ----

  protected onTicketStatusChange(value: number | null): void {
    this.ticketStatusFilter.set(value);
    this.ticketPageNumber.set(1);
    this.loadTickets();
  }

  protected pageTickets(delta: number): void {
    this.ticketPageNumber.update((p) => p + delta);
    this.loadTickets();
  }

  private loadTickets(): void {
    this.essService.listMyTickets(this.ticketStatusFilter(), this.ticketPageNumber(), 20).subscribe((page) => {
      this.tickets.set([...page.items]);
      this.ticketTotalCount.set(page.totalCount);
      this.ticketTotalPages.set(Math.max(page.totalPages, 1));
    });
  }

  protected submitTicket(): void {
    if (!this.ticketSubject || !this.ticketDescription) {
      return;
    }

    this.submittingTicket.set(true);

    this.essService
      .submitTicket({
        category: this.ticketCategory,
        priority: this.ticketPriority,
        subject: this.ticketSubject,
        description: this.ticketDescription,
      })
      .subscribe({
        next: (id) => {
          this.toastService.success('Ticket submitted.');
          this.ticketSubject = '';
          this.ticketDescription = '';
          this.submittingTicket.set(false);
          this.loadTickets();
          this.essService.getMyTicketById(id).subscribe((t) => this.selectedTicket.set(t));
        },
        error: () => {
          this.toastService.error('Failed to submit ticket.');
          this.submittingTicket.set(false);
        },
      });
  }

  protected openTicket(ticket: HrTicket): void {
    this.essService.getMyTicketById(ticket.id).subscribe((t) => this.selectedTicket.set(t));
  }

  protected addTicketComment(ticket: HrTicket): void {
    if (!this.newTicketCommentInput) {
      return;
    }

    this.addingTicketComment.set(true);

    this.essService.addMyTicketComment(ticket.id, this.newTicketCommentInput).subscribe({
      next: () => {
        this.toastService.success('Comment added.');
        this.newTicketCommentInput = '';
        this.addingTicketComment.set(false);
      },
      error: () => {
        this.toastService.error('Failed to add comment.');
        this.addingTicketComment.set(false);
      },
    });
  }
}
