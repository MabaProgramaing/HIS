import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeDocument, DOCUMENT_TYPES, VERIFICATION_STATUSES } from '../documents/document.models';
import { AttendanceRecord } from '../attendance/attendance.models';
import { AttendanceAdjustmentRequest, ADJUSTMENT_TYPES } from '../attendance-adjustments/attendance-adjustment.models';
import { RosterEntry, RosterPeriod } from '../rostering/roster.models';
import { ShiftSwapRequest } from '../shift-marketplace/shift-marketplace.models';
import { LeaveRequest } from '../leave-requests/leave-requests.models';
import { OvertimeRequest } from '../overtime/overtime.models';
import { ProbationRecordSummary } from '../probation/probation.models';
import { PerformanceReview, PERFORMANCE_REVIEW_STATUSES } from '../performance-reviews/performance-reviews.models';
import { PerformanceGoal, GOAL_STATUSES } from '../goals/goals.models';
import { TrainingComplianceRow } from '../training/training.models';
import { Credential } from '../credentials/credential.models';
import { CompensationChangeRequest, COMPENSATION_CHANGE_TYPES, COMPENSATION_REQUEST_STATUSES } from '../compensation-requests/compensation-requests.models';
import { Requisition } from '../requisitions/requisition.models';
import { REQUISITION_STATUSES } from '../requisitions/requisition.models';
import { WorkforcePlanningSummary } from '../workforce-planning/workforce-planning.models';
import { WorkforceCostingReport } from '../workforce-costing/workforce-costing.models';
import { MssService } from './mss.service';

type MssTab =
  | 'profile'
  | 'attendance'
  | 'roster'
  | 'approvals'
  | 'documents'
  | 'probation'
  | 'performance'
  | 'goals'
  | 'training'
  | 'credentials'
  | 'workforce'
  | 'requisitions'
  | 'salary-reviews';

const TAB_IDS: MssTab[] = [
  'profile',
  'attendance',
  'roster',
  'approvals',
  'documents',
  'probation',
  'performance',
  'goals',
  'training',
  'credentials',
  'workforce',
  'requisitions',
  'salary-reviews',
];

/** Maps each tab id to its `mss.tabs.*` translation key -- `salary-reviews` can't be used as a key segment as-is. */
const TAB_TRANSLATION_KEYS: Record<MssTab, string> = {
  profile: 'profile',
  attendance: 'attendance',
  roster: 'roster',
  approvals: 'approvals',
  documents: 'documents',
  probation: 'probation',
  performance: 'performance',
  goals: 'goals',
  training: 'training',
  credentials: 'credentials',
  workforce: 'workforce',
  requisitions: 'requisitions',
  'salary-reviews': 'salaryReviews',
};

const TAB_ICONS: Record<MssTab, string> = {
  profile: 'pi-users',
  attendance: 'pi-calendar-clock',
  roster: 'pi-table',
  approvals: 'pi-check-square',
  documents: 'pi-folder',
  probation: 'pi-hourglass',
  performance: 'pi-chart-line',
  goals: 'pi-flag',
  training: 'pi-graduation-cap',
  credentials: 'pi-stamp',
  workforce: 'pi-sitemap',
  requisitions: 'pi-megaphone',
  'salary-reviews': 'pi-dollar',
};

// Same shape as the ESS page: a handful of groups up front, each group's tabs one click away.
// Approvals stands alone because it is the one a manager opens daily, and it carries the count.
const TAB_GROUPS: { id: string; icon: string; tabs: MssTab[] }[] = [
  { id: 'team', icon: 'pi-users', tabs: ['profile', 'documents', 'probation'] },
  { id: 'time', icon: 'pi-calendar-clock', tabs: ['attendance', 'roster'] },
  { id: 'approvals', icon: 'pi-check-square', tabs: ['approvals'] },
  { id: 'growth', icon: 'pi-chart-line', tabs: ['performance', 'goals', 'training', 'credentials'] },
  { id: 'planning', icon: 'pi-sitemap', tabs: ['workforce', 'requisitions', 'salary-reviews'] },
];


const REQUISITION_STATUS_OPTIONS = REQUISITION_STATUSES.map((label, index) => ({ value: index + 1, label }));

/** `name` matches requisition.models.ts REQUISITION_STATUSES (GreenLand.Domain.Entities.Hr.RequisitionStatus.ToString()).
 * That file has not been converted to the translationKey pattern yet, so this local, MSS-scoped mapping backs the
 * `mss.requisitions.statuses.*` keys instead of touching the shared model (which is still consumed as raw strings by
 * the not-yet-converted requisition list/form pages). */
const REQUISITION_STATUS_ENTRIES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'PendingApproval', translationKey: 'pendingApproval' },
  { name: 'Approved', translationKey: 'approved' },
  { name: 'Rejected', translationKey: 'rejected' },
  { name: 'Published', translationKey: 'published' },
  { name: 'OnHold', translationKey: 'onHold' },
  { name: 'Closed', translationKey: 'closed' },
  { name: 'Cancelled', translationKey: 'cancelled' },
] as const;

/** `name` matches employee.models.ts EMPLOYMENT_STATUSES. That file has not been converted to the translationKey
 * pattern yet, so this local mapping backs the `mss.team.employmentStatuses.*` keys. */
const TEAM_EMPLOYMENT_STATUS_ENTRIES = [
  { name: 'Active', translationKey: 'active' },
  { name: 'OnLeave', translationKey: 'onLeave' },
  { name: 'Suspended', translationKey: 'suspended' },
  { name: 'Terminated', translationKey: 'terminated' },
] as const;

/** `name` matches roster.models.ts ROSTER_PERIOD_STATUSES. That file has not been converted to the translationKey
 * pattern yet, so this local mapping backs the `mss.roster.periodStatuses.*` keys. */
const ROSTER_PERIOD_STATUS_ENTRIES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'Review', translationKey: 'review' },
  { name: 'Approval', translationKey: 'approval' },
  { name: 'Published', translationKey: 'published' },
  { name: 'Modified', translationKey: 'modified' },
  { name: 'Locked', translationKey: 'locked' },
  { name: 'Closed', translationKey: 'closed' },
] as const;

/** `name` matches credential.models.ts CREDENTIAL_STATUSES. That file has not been converted to the translationKey
 * pattern yet, so this local mapping backs the `mss.credentials.statuses.*` keys. */
const CREDENTIAL_STATUS_ENTRIES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'PendingVerification', translationKey: 'pendingVerification' },
  { name: 'Verified', translationKey: 'verified' },
  { name: 'Rejected', translationKey: 'rejected' },
  { name: 'Expiring', translationKey: 'expiring' },
  { name: 'Expired', translationKey: 'expired' },
  { name: 'Suspended', translationKey: 'suspended' },
  { name: 'Revoked', translationKey: 'revoked' },
] as const;

/** `name` matches credential.models.ts CREDENTIAL_CATEGORIES. That file has not been converted to the translationKey
 * pattern yet, so this local mapping backs the `mss.credentials.categories.*` keys. */
const CREDENTIAL_CATEGORY_ENTRIES = [
  { name: 'ProfessionalLicense', translationKey: 'professionalLicense' },
  { name: 'ProfessionalRegistration', translationKey: 'professionalRegistration' },
  { name: 'UniversityDegree', translationKey: 'universityDegree' },
  { name: 'BoardCertification', translationKey: 'boardCertification' },
  { name: 'Residency', translationKey: 'residency' },
  { name: 'Fellowship', translationKey: 'fellowship' },
  { name: 'Specialty', translationKey: 'specialty' },
  { name: 'Subspecialty', translationKey: 'subspecialty' },
  { name: 'Bls', translationKey: 'bls' },
  { name: 'Acls', translationKey: 'acls' },
  { name: 'Pals', translationKey: 'pals' },
  { name: 'Atls', translationKey: 'atls' },
  { name: 'ProfessionalMembership', translationKey: 'professionalMembership' },
  { name: 'Other', translationKey: 'other' },
] as const;

/** `name` matches the computed "status" values from GetTrainingComplianceMatrixQueryHandler (Completed / Expired /
 * Expiring / Missing / Scheduled). There is no shared enum array for this derived status, so this local mapping
 * backs the `mss.training.statuses.*` keys. */
const TRAINING_COMPLIANCE_STATUS_ENTRIES = [
  { name: 'Completed', translationKey: 'completed' },
  { name: 'Expired', translationKey: 'expired' },
  { name: 'Expiring', translationKey: 'expiring' },
  { name: 'Missing', translationKey: 'missing' },
  { name: 'Scheduled', translationKey: 'scheduled' },
] as const;

@Component({
  selector: 'his-hr-mss-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DatePipe, InputComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        @if (notLinked()) {
          <h1>{{ 'mss.title' | translate }}</h1>
          <div class="ess-hero__empty">
            <i class="pi pi-users ess-hero__empty-icon" aria-hidden="true"></i>
            <p class="master-data-page__empty">{{ 'mss.notLinked' | translate }}</p>
          </div>
        }

        @if (!notLinked()) {
        <section class="ess-hero">
          <div class="ess-hero__identity">
            <div class="ess-hero__avatar"><i class="pi pi-users" aria-hidden="true"></i></div>
            <div class="ess-hero__meta">
              <h1 class="ess-hero__name">{{ 'mss.title' | translate }}</h1>
              <p class="ess-hero__role">{{ 'mss.hero.subtitle' | translate }}</p>
            </div>
          </div>
          <div class="ess-hero__stats">
            <div class="ess-hero__stat">
              <span class="ess-hero__stat-value">{{ teamSize() }}</span>
              <span class="ess-hero__stat-label">{{ 'mss.hero.teamSize' | translate }}</span>
            </div>
            <div class="ess-hero__stat" [class.ess-hero__stat--attention]="pendingApprovalsCount() > 0">
              <span class="ess-hero__stat-value">{{ pendingApprovalsCount() }}</span>
              <span class="ess-hero__stat-label">{{ 'mss.hero.pendingApprovals' | translate }}</span>
            </div>
          </div>
        </section>

        <div class="ess-hero__tabs">
          <div class="ess-hero__groups" role="tablist">
            @for (group of tabGroups; track group.id) {
              <button
                type="button"
                role="tab"
                class="ess-hero__tab"
                [class.ess-hero__tab--active]="activeGroup().id === group.id"
                [attr.aria-selected]="activeGroup().id === group.id"
                (click)="setTab(group.tabs[0])"
              >
                <i class="pi {{ group.icon }}" aria-hidden="true"></i>
                {{ ('mss.tabGroups.' + group.id) | translate }}
                @if (group.id === 'approvals' && pendingApprovalsCount() > 0) {
                  <span class="ess-hero__tab-count">{{ pendingApprovalsCount() }}</span>
                }
              </button>
            }
          </div>
          @if (activeGroupTabs().length > 1) {
            <div class="ess-hero__subtabs" role="tablist">
              @for (tab of activeGroupTabs(); track tab.id) {
                <button
                  type="button"
                  role="tab"
                  class="ess-hero__subtab"
                  [class.ess-hero__subtab--active]="activeTab() === tab.id"
                  [attr.aria-selected]="activeTab() === tab.id"
                  (click)="setTab(tab.id)"
                >
                  <i class="pi {{ tab.icon }}" aria-hidden="true"></i>
                  {{ tab.label }}
                </button>
              }
            </div>
          }
        </div>

        <!-- Team Profile -->
        @if (activeTab() === 'profile') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'mss.team.title' | translate }}</h2>
            @if (teamProfileRows().length === 0) {
              <p class="master-data-page__empty">{{ 'mss.team.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>{{ 'mss.fields.number' | translate }}</th><th>{{ 'common.name' | translate }}</th><th>{{ 'mss.fields.position' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                  <tbody>
                    @for (e of teamProfileRows(); track e.id) {
                      <tr><td class="master-data-page__code">{{ e.employeeNumber }}</td><td>{{ e.fullName }}</td><td>{{ e.currentPositionCode }} — {{ e.currentJobName }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(e.employmentStatus)">{{ e.employmentStatusLabel }}</span></td></tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        <!-- Team Attendance -->
        @if (activeTab() === 'attendance') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'mss.attendance.title' | translate }}</h2>
            <div class="ess-filters">
              <gl-input type="date" [label]="'mss.attendance.dateFrom' | translate" [(ngModel)]="attDateFrom" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
              <gl-input type="date" [label]="'mss.attendance.dateTo' | translate" [(ngModel)]="attDateTo" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
              <label class="master-data-page__toggle">
                <input type="checkbox" [(ngModel)]="attExceptionsOnly" [ngModelOptions]="{ standalone: true }" />
                {{ 'mss.attendance.exceptionsOnly' | translate }}
              </label>
              <gl-button [disabled]="!attDateFrom || !attDateTo" (pressed)="loadTeamAttendance()">{{ 'mss.attendance.load' | translate }}</gl-button>
            </div>
            @if (teamAttendance().length === 0) {
              <p class="master-data-page__empty">{{ 'mss.attendance.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'mss.fields.date' | translate }}</th><th>{{ 'mss.attendance.columnCheckIn' | translate }}</th><th>{{ 'mss.attendance.columnCheckOut' | translate }}</th><th>{{ 'mss.attendance.columnLateMinutes' | translate }}</th></tr></thead>
                  <tbody>
                    @for (a of teamAttendance(); track a.id) {
                      <tr><td>{{ a.employeeName }}</td><td>{{ a.attendanceDate }}</td><td>{{ (a.checkInAt | date: 'HH:mm') ?? '—' }}</td><td>{{ (a.checkOutAt | date: 'HH:mm') ?? '—' }}</td><td>{{ a.lateMinutes }}</td></tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        <!-- Team Roster -->
        @if (activeTab() === 'roster') {
          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'mss.roster.title' | translate }}</h2>
              <label class="master-data-page__field">
                {{ 'mss.roster.period' | translate }}
                <select class="master-data-page__select" [ngModel]="selectedPeriodId()" (ngModelChange)="onPeriodChange($event)">
                  <option [ngValue]="null">{{ 'mss.roster.selectPeriod' | translate }}</option>
                  @for (p of rosterPeriodOptions(); track p.id) { <option [ngValue]="p.id">{{ p.periodStart }} → {{ p.periodEnd }} ({{ p.statusLabel }})</option> }
                </select>
              </label>
            </div>
            @if (rosterEntries().length === 0) {
              <p class="master-data-page__empty">{{ 'mss.roster.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'mss.fields.date' | translate }}</th><th>{{ 'mss.roster.columnShift' | translate }}</th></tr></thead>
                  <tbody>
                    @for (e of rosterEntries(); track e.id) {
                      <tr><td>{{ e.employeeName ?? '—' }}</td><td>{{ e.entryDate }}</td><td>{{ e.shiftName }}</td></tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        <!-- Approvals -->
        @if (activeTab() === 'approvals') {
          <div class="master-data-page__grid master-data-page__grid--even">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'mss.approvals.pendingLeaveTitle' | translate }}</h2>
              @if (pendingLeave().length === 0) {
                <p class="master-data-page__empty">{{ 'mss.approvals.nothingPending' | translate }}</p>
              } @else {
                <gl-input [multiline]="true" [label]="'mss.approvals.rejectionReasonLabel' | translate" [(ngModel)]="leaveRejectReasonInput" [ngModelOptions]="{ standalone: true }" />
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'common.type' | translate }}</th><th>{{ 'mss.approvals.columnDates' | translate }}</th><th class="master-data-page__actions-col"></th></tr></thead>
                    <tbody>
                      @for (r of pendingLeave(); track r.id) {
                        <tr>
                          <td>{{ r.employeeName }}</td><td>{{ r.leaveTypeName }}</td><td>{{ r.startDate }} → {{ r.endDate }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="approveLeave(r)">{{ 'mss.approvals.approve' | translate }}</gl-button>
                            <gl-button variant="ghost" [disabled]="!leaveRejectReasonInput" (pressed)="rejectLeave(r)">{{ 'mss.approvals.reject' | translate }}</gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'mss.approvals.pendingOvertimeTitle' | translate }}</h2>
              @if (pendingOvertime().length === 0) {
                <p class="master-data-page__empty">{{ 'mss.approvals.nothingPending' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'mss.fields.date' | translate }}</th><th>{{ 'mss.approvals.columnHours' | translate }}</th><th class="master-data-page__actions-col"></th></tr></thead>
                    <tbody>
                      @for (o of pendingOvertime(); track o.id) {
                        <tr>
                          <td>{{ o.employeeName }}</td><td>{{ o.overtimeDate }}</td><td>{{ o.requestedHours }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="approveOvertime(o)">{{ 'mss.approvals.approve' | translate }}</gl-button>
                            <gl-button variant="ghost" (pressed)="rejectOvertime(o)">{{ 'mss.approvals.reject' | translate }}</gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'mss.approvals.pendingCorrectionsTitle' | translate }}</h2>
              @if (pendingCorrectionRows().length === 0) {
                <p class="master-data-page__empty">{{ 'mss.approvals.nothingPending' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'mss.fields.date' | translate }}</th><th>{{ 'common.type' | translate }}</th><th class="master-data-page__actions-col"></th></tr></thead>
                    <tbody>
                      @for (c of pendingCorrectionRows(); track c.id) {
                        <tr>
                          <td>{{ c.employeeName }}</td><td>{{ c.attendanceDate }}</td><td>{{ c.adjustmentTypeLabel }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="approveCorrection(c)">{{ 'mss.approvals.approve' | translate }}</gl-button>
                            <gl-button variant="ghost" (pressed)="rejectCorrection(c)">{{ 'mss.approvals.reject' | translate }}</gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'mss.approvals.pendingSwapsTitle' | translate }}</h2>
              @if (pendingSwaps().length === 0) {
                <p class="master-data-page__empty">{{ 'mss.approvals.nothingPending' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'mss.approvals.columnRequester' | translate }}</th><th>{{ 'mss.approvals.columnTarget' | translate }}</th><th class="master-data-page__actions-col"></th></tr></thead>
                    <tbody>
                      @for (s of pendingSwaps(); track s.id) {
                        <tr>
                          <td>{{ s.requesterEmployeeName }}</td><td>{{ s.targetEmployeeName }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="approveSwap(s)">{{ 'mss.approvals.approve' | translate }}</gl-button>
                            <gl-button variant="ghost" (pressed)="rejectSwap(s)">{{ 'mss.approvals.reject' | translate }}</gl-button>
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

        <!-- Team Documents -->
        @if (activeTab() === 'documents') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'mss.documents.title' | translate }}</h2>
            @if (teamDocumentRows().length === 0) {
              <p class="master-data-page__empty">{{ 'mss.documents.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'common.type' | translate }}</th><th>{{ 'mss.fields.expiry' | translate }}</th><th>{{ 'mss.documents.columnVerification' | translate }}</th></tr></thead>
                  <tbody>
                    @for (d of teamDocumentRows(); track d.id) {
                      <tr><td>{{ d.employeeName }}</td><td>{{ d.documentTypeLabel }}</td><td>{{ d.expiryDate ?? '—' }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(d.verificationStatus)">{{ d.verificationStatusLabel }}</span></td></tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        <!-- Team Probation -->
        @if (activeTab() === 'probation') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'mss.probation.title' | translate }}</h2>
            @if (teamProbationRows().length === 0) {
              <p class="master-data-page__empty">{{ 'mss.probation.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'mss.probation.columnStart' | translate }}</th><th>{{ 'mss.probation.columnEnds' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                  <tbody>
                    @for (p of teamProbationRows(); track p.id) {
                      <tr><td>{{ p.employeeName }}</td><td>{{ p.startDate }}</td><td>{{ p.currentEndDate }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(p.status)">{{ p.statusLabel }}</span></td></tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        <!-- Team Performance -->
        @if (activeTab() === 'performance') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'mss.performance.title' | translate }}</h2>
            @if (teamPerformanceReviewRows().length === 0) {
              <p class="master-data-page__empty">{{ 'mss.performance.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'mss.performance.columnCycle' | translate }}</th><th>{{ 'mss.performance.columnOverallScore' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                  <tbody>
                    @for (r of teamPerformanceReviewRows(); track r.id) {
                      <tr><td>{{ r.employeeName }}</td><td>{{ r.cycleName }}</td><td>{{ r.overallScore ?? '—' }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(r.status)">{{ r.statusLabel }}</span></td></tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        <!-- Team Goals -->
        @if (activeTab() === 'goals') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'mss.goals.title' | translate }}</h2>
            @if (teamGoalRows().length === 0) {
              <p class="master-data-page__empty">{{ 'mss.goals.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'mss.goals.columnDescription' | translate }}</th><th>{{ 'mss.goals.columnDue' | translate }}</th><th>{{ 'mss.goals.columnProgress' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                  <tbody>
                    @for (g of teamGoalRows(); track g.id) {
                      <tr><td>{{ g.employeeName }}</td><td>{{ g.description }}</td><td>{{ g.dueDate }}</td><td>{{ g.progressPercent }}%</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(g.status)">{{ g.statusLabel }}</span></td></tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        <!-- Training Compliance -->
        @if (activeTab() === 'training') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'mss.training.title' | translate }}</h2>
            @if (trainingComplianceRows().length === 0) {
              <p class="master-data-page__empty">{{ 'mss.training.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'mss.training.columnCourses' | translate }}</th></tr></thead>
                  <tbody>
                    @for (row of trainingComplianceRows(); track row.employeeId) {
                      <tr>
                        <td>{{ row.employeeName }}</td>
                        <td>
                          <div class="ess-chips">
                            @for (c of row.courses; track c.courseId) {
                              <span class="ess-chip">{{ c.courseName }} <span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(c.status)">{{ c.statusLabel }}</span></span>
                            }
                          </div>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        <!-- Credential Expiry -->
        @if (activeTab() === 'credentials') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'mss.credentials.title' | translate }}</h2>
            <div class="ess-filters">
              <gl-input [label]="'mss.credentials.daysAhead' | translate" type="number" [(ngModel)]="credentialDaysAhead" [ngModelOptions]="{ standalone: true }" />
              <gl-button (pressed)="loadCredentialExpiry()">{{ 'mss.credentials.refresh' | translate }}</gl-button>
            </div>
            @if (credentialExpiryRows().length === 0) {
              <p class="master-data-page__empty">{{ 'mss.credentials.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'mss.credentials.columnCategory' | translate }}</th><th>{{ 'mss.fields.expiry' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                  <tbody>
                    @for (c of credentialExpiryRows(); track c.id) {
                      <tr><td>{{ c.employeeName }}</td><td>{{ c.categoryLabel }}</td><td>{{ c.expiryDate }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(c.status)">{{ c.statusLabel }}</span></td></tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        <!-- Headcount & Cost -->
        @if (activeTab() === 'workforce') {
          <section class="master-data-page__card">
            <div class="ess-filters">
              <gl-input type="date" [label]="'mss.workforce.periodStart' | translate" [(ngModel)]="workforcePeriodStart" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
              <gl-input type="date" [label]="'mss.workforce.periodEnd' | translate" [(ngModel)]="workforcePeriodEnd" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
              <gl-button [disabled]="!workforcePeriodStart || !workforcePeriodEnd" (pressed)="loadWorkforce()">{{ 'mss.workforce.load' | translate }}</gl-button>
            </div>
          </section>

          <div class="master-data-page__grid master-data-page__grid--even">

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'mss.workforce.headcountTitle' | translate }}</h2>
              @if (headcount(); as h) {
                @if (h.rows.length === 0) {
                  <p class="master-data-page__empty">{{ 'mss.workforce.headcountEmpty' | translate }}</p>
                } @else {
                  <div class="master-data-page__table-wrap">
                    <table class="master-data-page__table">
                      <thead><tr><th>{{ 'mss.fields.orgUnit' | translate }}</th><th>{{ 'mss.workforce.headcountTitle' | translate }}</th><th>{{ 'mss.fields.vacancies' | translate }}</th></tr></thead>
                      <tbody>
                        @for (r of h.rows; track r.orgUnitId) {
                          <tr><td>{{ r.orgUnitName }}</td><td>{{ r.currentHeadcount }}</td><td>{{ r.vacancies }}</td></tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
              } @else {
                <p class="master-data-page__empty">{{ 'mss.workforce.headcountPrompt' | translate }}</p>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'mss.workforce.costTitle' | translate }}</h2>
              @if (workforceCost(); as w) {
                @if (w.rows.length === 0) {
                  <p class="master-data-page__empty">{{ 'mss.workforce.costEmpty' | translate }}</p>
                } @else {
                  <div class="master-data-page__table-wrap">
                    <table class="master-data-page__table">
                      <thead><tr><th>{{ 'mss.fields.orgUnit' | translate }}</th><th>{{ 'mss.workforce.columnSalaryCost' | translate }}</th><th>{{ 'mss.workforce.columnTotalCost' | translate }}</th></tr></thead>
                      <tbody>
                        @for (r of w.rows; track r.orgUnitId) {
                          <tr><td>{{ r.orgUnitName }}</td><td>{{ r.salaryCost }}</td><td>{{ r.totalCost }}</td></tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
              } @else {
                <p class="master-data-page__empty">{{ 'mss.workforce.costPrompt' | translate }}</p>
              }
            </section>
          </div>
        }

        <!-- Open Requisitions -->
        @if (activeTab() === 'requisitions') {
          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'mss.tabs.requisitions' | translate }}</h2>
              <label class="master-data-page__field">
                {{ 'common.status' | translate }}
                <select class="master-data-page__select" [ngModel]="requisitionStatusFilter()" (ngModelChange)="onRequisitionStatusChange($event)">
                  <option [ngValue]="null">{{ 'mss.requisitions.allStatuses' | translate }}</option>
                  @for (s of requisitionStatuses(); track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                </select>
              </label>
            </div>
            @if (requisitionRows().length === 0) {
              <p class="master-data-page__empty">{{ 'mss.requisitions.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>{{ 'mss.fields.number' | translate }}</th><th>{{ 'mss.fields.position' | translate }}</th><th>{{ 'mss.fields.vacancies' | translate }}</th><th>{{ 'mss.requisitions.columnFilled' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                  <tbody>
                    @for (r of requisitionRows(); track r.id) {
                      <tr><td class="master-data-page__code">{{ r.requisitionNumber }}</td><td>{{ r.positionCode }} — {{ r.jobName }}</td><td>{{ r.vacancyCount }}</td><td>{{ r.filledCount }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(r.status)">{{ r.statusLabel }}</span></td></tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        <!-- Salary Reviews -->
        @if (activeTab() === 'salary-reviews') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'mss.salaryReviews.title' | translate }}</h2>
            @if (salaryReviewRows().length === 0) {
              <p class="master-data-page__empty">{{ 'mss.salaryReviews.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>{{ 'mss.fields.employee' | translate }}</th><th>{{ 'mss.salaryReviews.columnChangeType' | translate }}</th><th>{{ 'mss.salaryReviews.columnCurrent' | translate }}</th><th>{{ 'mss.salaryReviews.columnProposed' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                  <tbody>
                    @for (r of salaryReviewRows(); track r.id) {
                      <tr><td>{{ r.employeeName }}</td><td>{{ r.changeTypeLabel }}</td><td>{{ r.currentSalary }}</td><td>{{ r.proposedSalary }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(r.status)">{{ r.statusLabel }}</span></td></tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }
        }
      </div>
    </gl-app-shell-layout>
  `,
  // One stylesheet for both self-service pages, so the manager's view cannot drift from the employee's.
  styleUrl: '../ess/ess.page.scss',
})
export class MssPage {
  private readonly mssService = inject(MssService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly tabs = computed(() => {
    this.translate.currentLang();
    return TAB_IDS.map((id) => ({ id, label: this.translate.instant(`mss.tabs.${TAB_TRANSLATION_KEYS[id]}`), icon: TAB_ICONS[id] }));
  });
  protected readonly tabGroups = TAB_GROUPS;
  protected readonly activeTab = signal<MssTab>('profile');
  protected readonly activeGroup = computed(() => TAB_GROUPS.find((g) => g.tabs.includes(this.activeTab())) ?? TAB_GROUPS[0]);
  protected readonly activeGroupTabs = computed(() => this.activeGroup().tabs.flatMap((id) => this.tabs().filter((t) => t.id === id)));
  private readonly loadedTabs = new Set<MssTab>();

  protected readonly requisitionStatuses = computed(() => {
    this.translate.currentLang();
    return REQUISITION_STATUS_OPTIONS.map((o) => ({
      value: o.value,
      label: this.lookupLabel(REQUISITION_STATUS_ENTRIES, o.label, 'mss.requisitions.statuses'),
    }));
  });

  // Team Profile
  protected readonly teamProfile = signal<Employee[]>([]);
  protected readonly teamProfileRows = computed(() => {
    this.translate.currentLang();
    return this.teamProfile().map((e) => ({
      ...e,
      employmentStatusLabel: this.lookupLabel(TEAM_EMPLOYMENT_STATUS_ENTRIES, e.employmentStatus, 'mss.team.employmentStatuses'),
    }));
  });
  protected readonly notLinked = signal(false);
  protected readonly teamSize = computed(() => this.teamProfile().length);
  protected readonly pendingApprovalsCount = computed(
    () => this.pendingLeave().length + this.pendingOvertime().length + this.pendingCorrections().length + this.pendingSwaps().length,
  );

  // Team Attendance
  protected readonly teamAttendance = signal<AttendanceRecord[]>([]);
  protected attDateFrom = '';
  protected attDateTo = '';
  protected attExceptionsOnly = false;

  // Team Roster
  protected readonly rosterPeriods = signal<RosterPeriod[]>([]);
  protected readonly rosterPeriodOptions = computed(() => {
    this.translate.currentLang();
    return this.rosterPeriods().map((p) => ({
      ...p,
      statusLabel: this.lookupLabel(ROSTER_PERIOD_STATUS_ENTRIES, p.status, 'mss.roster.periodStatuses'),
    }));
  });
  protected readonly selectedPeriodId = signal<string | null>(null);
  protected readonly rosterEntries = signal<RosterEntry[]>([]);

  // Approvals
  protected leaveRejectReasonInput = '';
  protected readonly pendingLeave = signal<LeaveRequest[]>([]);
  protected readonly pendingOvertime = signal<OvertimeRequest[]>([]);
  protected readonly pendingCorrections = signal<AttendanceAdjustmentRequest[]>([]);
  protected readonly pendingCorrectionRows = computed(() => {
    this.translate.currentLang();
    return this.pendingCorrections().map((c) => ({
      ...c,
      adjustmentTypeLabel: this.lookupLabel(ADJUSTMENT_TYPES, c.adjustmentType, 'attendanceAdjustments.types'),
    }));
  });
  protected readonly pendingSwaps = signal<ShiftSwapRequest[]>([]);

  // Team Documents / Probation / Performance / Goals
  protected readonly teamDocuments = signal<EmployeeDocument[]>([]);
  protected readonly teamDocumentRows = computed(() => {
    this.translate.currentLang();
    return this.teamDocuments().map((d) => ({
      ...d,
      documentTypeLabel: this.lookupLabel(DOCUMENT_TYPES, d.documentType, 'documents.types'),
      verificationStatusLabel: this.lookupLabel(VERIFICATION_STATUSES, d.verificationStatus, 'documents.verificationStatuses'),
    }));
  });
  protected readonly teamProbation = signal<ProbationRecordSummary[]>([]);
  protected readonly teamProbationRows = computed(() => {
    this.translate.currentLang();
    return this.teamProbation().map((p) => ({ ...p, statusLabel: this.probationStatusLabel(p.status) }));
  });
  protected readonly teamPerformanceReviews = signal<PerformanceReview[]>([]);
  protected readonly teamPerformanceReviewRows = computed(() => {
    this.translate.currentLang();
    return this.teamPerformanceReviews().map((r) => ({
      ...r,
      statusLabel: this.lookupLabel(PERFORMANCE_REVIEW_STATUSES, r.status, 'performanceReviews.statuses'),
    }));
  });
  protected readonly teamGoals = signal<PerformanceGoal[]>([]);
  protected readonly teamGoalRows = computed(() => {
    this.translate.currentLang();
    return this.teamGoals().map((g) => ({ ...g, statusLabel: this.lookupLabel(GOAL_STATUSES, g.status, 'goals.statuses') }));
  });

  // Training Compliance / Credential Expiry
  protected readonly trainingCompliance = signal<TrainingComplianceRow[]>([]);
  protected readonly trainingComplianceRows = computed(() => {
    this.translate.currentLang();
    return this.trainingCompliance().map((row) => ({
      ...row,
      courses: row.courses.map((c) => ({
        ...c,
        statusLabel: this.lookupLabel(TRAINING_COMPLIANCE_STATUS_ENTRIES, c.status, 'mss.training.statuses'),
      })),
    }));
  });
  protected readonly credentialExpiry = signal<Credential[]>([]);
  protected readonly credentialExpiryRows = computed(() => {
    this.translate.currentLang();
    return this.credentialExpiry().map((c) => ({
      ...c,
      categoryLabel: this.lookupLabel(CREDENTIAL_CATEGORY_ENTRIES, c.category, 'mss.credentials.categories'),
      statusLabel: this.lookupLabel(CREDENTIAL_STATUS_ENTRIES, c.status, 'mss.credentials.statuses'),
    }));
  });
  protected credentialDaysAhead = 90;

  // Headcount & Workforce Cost
  protected readonly headcount = signal<WorkforcePlanningSummary | null>(null);
  protected readonly workforceCost = signal<WorkforceCostingReport | null>(null);
  protected workforcePeriodStart = '';
  protected workforcePeriodEnd = '';

  // Requisitions / Salary Reviews
  protected readonly requisitions = signal<Requisition[]>([]);
  protected readonly requisitionRows = computed(() => {
    this.translate.currentLang();
    return this.requisitions().map((r) => ({
      ...r,
      statusLabel: this.lookupLabel(REQUISITION_STATUS_ENTRIES, r.status, 'mss.requisitions.statuses'),
    }));
  });
  protected readonly requisitionStatusFilter = signal<number | null>(null);
  protected readonly salaryReviews = signal<CompensationChangeRequest[]>([]);
  protected readonly salaryReviewRows = computed(() => {
    this.translate.currentLang();
    return this.salaryReviews().map((r) => ({
      ...r,
      changeTypeLabel: this.lookupLabel(COMPENSATION_CHANGE_TYPES, r.changeType, 'compensationRequests.changeTypes'),
      statusLabel: this.lookupLabel(COMPENSATION_REQUEST_STATUSES, r.status, 'compensationRequests.statuses'),
    }));
  });

  constructor() {
    this.loadTeamProfile();
    this.loadApprovals();
    this.loadedTabs.add('approvals');
  }

  protected readonly badgeTone = statusBadgeTone;

  protected setTab(tab: MssTab): void {
    this.activeTab.set(tab);

    if (this.loadedTabs.has(tab)) {
      return;
    }

    this.loadedTabs.add(tab);

    switch (tab) {
      case 'attendance': {
        const today = localDateKey();
        const weekAgo = localDateKey(new Date(Date.now() - 7 * 24 * 60 * 60 * 1000));
        this.attDateFrom = weekAgo;
        this.attDateTo = today;
        this.loadTeamAttendance();
        break;
      }
      case 'roster':
        this.mssService.listTeamRosterPeriods().subscribe((periods) => this.rosterPeriods.set([...periods]));
        break;
      case 'approvals':
        this.loadApprovals();
        break;
      case 'documents':
        this.mssService.listTeamDocuments(1, 50).subscribe((page) => this.teamDocuments.set([...page.items]));
        break;
      case 'probation':
        this.mssService.listTeamProbation(1, 50).subscribe((page) => this.teamProbation.set([...page.items]));
        break;
      case 'performance':
        this.mssService.listTeamPerformanceReviews(1, 50).subscribe((page) => this.teamPerformanceReviews.set([...page.items]));
        break;
      case 'goals':
        this.mssService.listTeamGoals(1, 50).subscribe((page) => this.teamGoals.set([...page.items]));
        break;
      case 'training':
        this.mssService.getTeamTrainingCompliance(1, 50).subscribe((page) => this.trainingCompliance.set([...page.items]));
        break;
      case 'credentials':
        this.loadCredentialExpiry();
        break;
      case 'requisitions':
        this.loadRequisitions();
        break;
      case 'salary-reviews':
        this.mssService.listPendingSalaryReviews(1, 50).subscribe((page) => this.salaryReviews.set([...page.items]));
        break;
    }
  }

  private loadTeamProfile(): void {
    this.mssService.getTeamProfile().subscribe({
      next: (team) => this.teamProfile.set([...team]),
      error: (err) => {
        if (err?.title === 'Ess.NoLinkedEmployee') {
          this.notLinked.set(true);
          return;
        }

        this.toastService.error(this.translate.instant('mss.team.toast.loadFailed'));
      },
    });
  }

  protected loadTeamAttendance(): void {
    if (!this.attDateFrom || !this.attDateTo) {
      return;
    }

    this.mssService.listTeamAttendance(this.attDateFrom, this.attDateTo, this.attExceptionsOnly).subscribe((records) => this.teamAttendance.set([...records]));
  }

  protected onPeriodChange(periodId: string | null): void {
    this.selectedPeriodId.set(periodId);
    this.rosterEntries.set([]);

    if (periodId) {
      this.mssService.listTeamRosterEntries(periodId).subscribe((entries) => this.rosterEntries.set([...entries]));
    }
  }

  private loadApprovals(): void {
    this.mssService.listPendingLeaveApprovals().subscribe((items) => this.pendingLeave.set([...items]));
    this.mssService.listPendingOvertimeApprovals().subscribe((items) => this.pendingOvertime.set([...items]));
    this.mssService.listPendingAttendanceCorrectionApprovals().subscribe((items) => this.pendingCorrections.set([...items]));
    this.mssService.listPendingShiftSwapApprovals().subscribe((items) => this.pendingSwaps.set([...items]));
  }

  protected approveLeave(r: LeaveRequest): void {
    this.mssService.approveLeaveRequest(r.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('mss.approvals.toast.leaveApproved'));
        this.loadApprovals();
      },
      error: () => this.toastService.error(this.translate.instant('mss.approvals.toast.leaveApproveFailed')),
    });
  }

  protected rejectLeave(r: LeaveRequest): void {
    if (!this.leaveRejectReasonInput) {
      return;
    }

    this.mssService.rejectLeaveRequest(r.id, this.leaveRejectReasonInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('mss.approvals.toast.leaveRejected'));
        this.leaveRejectReasonInput = '';
        this.loadApprovals();
      },
      error: () => this.toastService.error(this.translate.instant('mss.approvals.toast.leaveRejectFailed')),
    });
  }

  protected approveOvertime(o: OvertimeRequest): void {
    this.mssService.approveOvertimeRequest(o.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('mss.approvals.toast.overtimeApproved'));
        this.loadApprovals();
      },
      error: () => this.toastService.error(this.translate.instant('mss.approvals.toast.overtimeApproveFailed')),
    });
  }

  protected rejectOvertime(o: OvertimeRequest): void {
    this.mssService.rejectOvertimeRequest(o.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('mss.approvals.toast.overtimeRejected'));
        this.loadApprovals();
      },
      error: () => this.toastService.error(this.translate.instant('mss.approvals.toast.overtimeRejectFailed')),
    });
  }

  protected approveCorrection(c: AttendanceAdjustmentRequest): void {
    this.mssService.approveAttendanceCorrection(c.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('mss.approvals.toast.correctionApproved'));
        this.loadApprovals();
      },
      error: () => this.toastService.error(this.translate.instant('mss.approvals.toast.correctionApproveFailed')),
    });
  }

  protected rejectCorrection(c: AttendanceAdjustmentRequest): void {
    this.mssService.rejectAttendanceCorrection(c.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('mss.approvals.toast.correctionRejected'));
        this.loadApprovals();
      },
      error: () => this.toastService.error(this.translate.instant('mss.approvals.toast.correctionRejectFailed')),
    });
  }

  protected approveSwap(s: ShiftSwapRequest): void {
    this.mssService.approveShiftSwapRequest(s.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('mss.approvals.toast.swapApproved'));
        this.loadApprovals();
      },
      error: () => this.toastService.error(this.translate.instant('mss.approvals.toast.swapApproveFailed')),
    });
  }

  protected rejectSwap(s: ShiftSwapRequest): void {
    this.mssService.rejectShiftSwapRequest(s.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('mss.approvals.toast.swapRejected'));
        this.loadApprovals();
      },
      error: () => this.toastService.error(this.translate.instant('mss.approvals.toast.swapRejectFailed')),
    });
  }

  protected loadCredentialExpiry(): void {
    this.mssService.getTeamCredentialExpiry(this.credentialDaysAhead).subscribe((items) => this.credentialExpiry.set([...items]));
  }

  protected loadWorkforce(): void {
    if (!this.workforcePeriodStart || !this.workforcePeriodEnd) {
      return;
    }

    this.mssService.getTeamHeadcount(this.workforcePeriodStart, this.workforcePeriodEnd).subscribe((summary) => this.headcount.set(summary));
    this.mssService.getTeamWorkforceCost(this.workforcePeriodStart, this.workforcePeriodEnd).subscribe((report) => this.workforceCost.set(report));
  }

  protected onRequisitionStatusChange(value: number | null): void {
    this.requisitionStatusFilter.set(value);
    this.loadRequisitions();
  }

  private loadRequisitions(): void {
    this.mssService.listOpenRequisitions(this.requisitionStatusFilter(), 1, 50).subscribe((page) => this.requisitions.set([...page.items]));
  }

  private probationStatusLabel(status: string): string {
    return this.translate.instant(`probation.statuses.${status.charAt(0).toLowerCase()}${status.slice(1)}`);
  }

  private lookupLabel(entries: ReadonlyArray<{ name: string; translationKey: string }>, name: string, namespace: string): string {
    const match = entries.find((e) => e.name === name);
    return match ? this.translate.instant(`${namespace}.${match.translationKey}`) : name;
  }
}
