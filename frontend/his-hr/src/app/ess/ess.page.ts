import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee, EMPLOYMENT_STATUSES } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EmployeeDocument, DOCUMENT_TYPES, VERIFICATION_STATUSES } from '../documents/document.models';
import { Contract, CONTRACT_TYPES, CONTRACT_STATUSES } from '../contracts/contract.models';
import { AttendanceRecord } from '../attendance/attendance.models';
import { AttendanceAdjustmentRequest, ADJUSTMENT_TYPES } from '../attendance-adjustments/attendance-adjustment.models';
import { RosterEntry, RosterPeriod, ROSTER_PERIOD_STATUSES } from '../rostering/roster.models';
import { ShiftSwapRequest, SHIFT_SWAP_TYPES, SHIFT_SWAP_STATUSES } from '../shift-marketplace/shift-marketplace.models';
import { LeaveBalance } from '../leave-balances/leave-balances.models';
import { LeaveRequest } from '../leave-requests/leave-requests.models';
import { LeaveType } from '../leave-config/leave-config.models';
import { OvertimeRequest, OVERTIME_TYPES, OVERTIME_STATUSES } from '../overtime/overtime.models';
import { ResignationRequest, RESIGNATION_REQUEST_STATUSES } from '../resignation-requests/resignation-requests.models';
import { Payslip, PAYSLIP_STATUSES } from '../payslips/payslips.models';
import { BenefitEnrollment, BENEFIT_ENROLLMENT_STATUSES } from '../benefits/benefits.models';
import { EmployeeDependent, DEPENDENT_RELATIONSHIPS } from '../employee-dependents/employee-dependents.models';
import { EmployeeLoan, LOAN_TYPES } from '../loans/loans.models';
import { ExpenseClaim, EXPENSE_CATEGORIES } from '../expense-claims/expense-claims.models';
import { CostCenter } from '../cost-centers/cost-center.models';
import { TrainingEnrollment } from '../training/training.models';
import { Credential, CREDENTIAL_CATEGORIES, CREDENTIAL_STATUSES } from '../credentials/credential.models';
import { PerformanceGoal, GOAL_STATUSES } from '../goals/goals.models';
import { PerformanceReview, PERFORMANCE_REVIEW_TYPES, PERFORMANCE_REVIEW_STATUSES } from '../performance-reviews/performance-reviews.models';
import { GeneratedLetter, LETTER_TYPES } from '../letters/letter.models';
import {
  HrTicket,
  TICKET_CATEGORIES,
  TICKET_PRIORITIES,
  TICKET_STATUSES,
  ticketCategoryTranslationKey,
  ticketPriorityTranslationKey,
  ticketStatusTranslationKey,
} from '../hr-tickets/hr-tickets.models';
import { Survey, SurveyDetail, SURVEY_TYPES } from '../surveys/survey.models';
import { EssService } from './ess.service';

type EssTab =
  | 'profile'
  | 'documents'
  | 'attendance'
  | 'roster'
  | 'leave'
  | 'overtime'
  | 'resignation'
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

const TABS: { id: EssTab; translationKey: string; icon: string }[] = [
  { id: 'profile', translationKey: 'profile', icon: 'pi-user' },
  { id: 'documents', translationKey: 'documents', icon: 'pi-folder' },
  { id: 'attendance', translationKey: 'attendance', icon: 'pi-calendar-clock' },
  { id: 'roster', translationKey: 'roster', icon: 'pi-table' },
  { id: 'leave', translationKey: 'leave', icon: 'pi-calendar-minus' },
  { id: 'overtime', translationKey: 'overtime', icon: 'pi-stopwatch' },
  { id: 'resignation', translationKey: 'resignation', icon: 'pi-file-export' },
  { id: 'payslips', translationKey: 'payslips', icon: 'pi-receipt' },
  { id: 'benefits', translationKey: 'benefits', icon: 'pi-gift' },
  { id: 'loans', translationKey: 'loans', icon: 'pi-money-bill' },
  { id: 'expenses', translationKey: 'expenses', icon: 'pi-wallet' },
  { id: 'training', translationKey: 'training', icon: 'pi-graduation-cap' },
  { id: 'credentials', translationKey: 'credentials', icon: 'pi-stamp' },
  { id: 'goals', translationKey: 'goals', icon: 'pi-flag' },
  { id: 'performance', translationKey: 'performance', icon: 'pi-chart-line' },
  { id: 'letters', translationKey: 'letters', icon: 'pi-envelope' },
  { id: 'surveys', translationKey: 'surveys', icon: 'pi-comment' },
  { id: 'tickets', translationKey: 'tickets', icon: 'pi-ticket' },
];

// Eighteen tabs in one strip wrapped to two rows; grouping them puts five choices in front of the
// employee and the rest one click away.
const TAB_GROUPS: { id: string; icon: string; tabs: EssTab[] }[] = [
  { id: 'me', icon: 'pi-user', tabs: ['profile', 'documents', 'credentials'] },
  { id: 'time', icon: 'pi-calendar-clock', tabs: ['attendance', 'roster', 'leave', 'overtime'] },
  { id: 'pay', icon: 'pi-wallet', tabs: ['payslips', 'benefits', 'loans', 'expenses'] },
  { id: 'growth', icon: 'pi-chart-line', tabs: ['training', 'goals', 'performance'] },
  { id: 'requests', icon: 'pi-inbox', tabs: ['letters', 'tickets', 'surveys', 'resignation'] },
];


/** Local option lists: `value` in each matches the corresponding GreenLand.Domain.Entities.Hr enum's int exactly
 * (verified against source). `translationKey` reuses the same i18n namespace as the entity's own feature area
 * (see the lookup helpers below for the exact namespace each one maps to). */
const CORRECTION_STATUSES = [
  { value: 1, name: 'Pending', translationKey: 'pending' },
  { value: 2, name: 'Applied', translationKey: 'applied' },
  { value: 3, name: 'Rejected', translationKey: 'rejected' },
];
const LEAVE_REQUEST_STATUSES = [
  { value: 1, name: 'Draft', translationKey: 'draft' },
  { value: 2, name: 'Pending', translationKey: 'pending' },
  { value: 3, name: 'Approved', translationKey: 'approved' },
  { value: 4, name: 'Rejected', translationKey: 'rejected' },
  { value: 5, name: 'Cancelled', translationKey: 'cancelled' },
];
const LOAN_STATUSES = [
  { value: 0, name: 'PendingApproval', translationKey: 'pendingApproval' },
  { value: 1, name: 'Approved', translationKey: 'approved' },
  { value: 2, name: 'Active', translationKey: 'active' },
  { value: 3, name: 'Completed', translationKey: 'completed' },
  { value: 4, name: 'Rejected', translationKey: 'rejected' },
  { value: 5, name: 'Cancelled', translationKey: 'cancelled' },
];
const EXPENSE_CLAIM_STATUSES = [
  { value: 0, name: 'Draft', translationKey: 'draft' },
  { value: 1, name: 'Pending', translationKey: 'pending' },
  { value: 2, name: 'Approved', translationKey: 'approved' },
  { value: 3, name: 'Rejected', translationKey: 'rejected' },
  { value: 4, name: 'Cancelled', translationKey: 'cancelled' },
];
const TRAINING_ENROLLMENT_STATUSES = [
  { value: 0, name: 'Enrolled', translationKey: 'enrolled' },
  { value: 1, name: 'Completed', translationKey: 'completed' },
  { value: 2, name: 'Failed', translationKey: 'failed' },
  { value: 3, name: 'NoShow', translationKey: 'noShow' },
  { value: 4, name: 'Cancelled', translationKey: 'cancelled' },
];

@Component({
  selector: 'his-hr-ess-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DatePipe, InputComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        @if (notLinked()) {
          <h1>{{ 'ess.title' | translate }}</h1>
          <div class="ess-hero__empty">
            <i class="pi pi-user ess-hero__empty-icon" aria-hidden="true"></i>
            <p class="master-data-page__empty">{{ 'ess.notLinked' | translate }}</p>
          </div>
        }

        @if (!notLinked()) {
        <section class="ess-hero">
          <div class="ess-hero__identity">
            <div class="ess-hero__avatar">{{ initials() }}</div>
            <div class="ess-hero__meta">
              <h1 class="ess-hero__name">{{ profile()?.fullName ?? ('ess.title' | translate) }}</h1>
              <p class="ess-hero__role">
                @if (profile(); as p) {
                  {{ p.currentJobName }} <span class="ess-hero__dot">&middot;</span> {{ p.currentPositionCode }}
                }
              </p>
              <div class="ess-hero__facts">
                @if (profile(); as p) {
                  <span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(p.employmentStatus)">{{ employmentStatusLabel(p.employmentStatus) }}</span>
                  <span class="ess-hero__fact"><i class="pi pi-id-card" aria-hidden="true"></i>{{ p.employeeNumber }}</span>
                  <span class="ess-hero__fact"><i class="pi pi-user" aria-hidden="true"></i>{{ 'ess.profile.manager' | translate }}: {{ p.currentManagerName ?? '—' }}</span>
                  <span class="ess-hero__fact"><i class="pi pi-calendar" aria-hidden="true"></i>{{ 'ess.profile.hired' | translate }} {{ p.hireDate }}</span>
                }
              </div>
            </div>
          </div>
          <div class="ess-hero__stats">
            <div class="ess-hero__stat">
              <span class="ess-hero__stat-value">{{ totalLeaveBalance() }}</span>
              <span class="ess-hero__stat-label">{{ 'ess.hero.leaveBalance' | translate }}</span>
            </div>
            <div class="ess-hero__stat">
              <span class="ess-hero__stat-value">{{ profile()?.fte ?? '—' }}</span>
              <span class="ess-hero__stat-label">{{ 'ess.profile.fte' | translate }}</span>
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
                {{ ('ess.tabGroups.' + group.id) | translate }}
              </button>
            }
          </div>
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
                {{ ('ess.tabs.' + tab.translationKey) | translate }}
              </button>
            }
          </div>
        </div>

        <!-- Profile -->
        @if (activeTab() === 'profile') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.profile.identityTitle' | translate }}</h2>
              @if (profile(); as p) {
                <dl class="ess-facts">
                  <dt>{{ 'ess.common.number' | translate }}</dt><dd>{{ p.employeeNumber }}</dd>
                  <dt>{{ 'ess.profile.position' | translate }}</dt><dd>{{ p.currentJobName }} · {{ p.currentPositionCode }}</dd>
                  <dt>{{ 'common.status' | translate }}</dt><dd>{{ employmentStatusLabel(p.employmentStatus) }}</dd>
                  <dt>{{ 'ess.profile.fte' | translate }}</dt><dd>{{ p.fte }}</dd>
                  <dt>{{ 'ess.profile.manager' | translate }}</dt><dd>{{ p.currentManagerName ?? '—' }}</dd>
                  <dt>{{ 'ess.profile.hired' | translate }}</dt><dd>{{ p.hireDate }}</dd>
                </dl>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.profile.contactTitle' | translate }}</h2>
              <form (ngSubmit)="saveContact()" class="master-data-page__form">
                <div class="ess-fields">
                  <gl-input [label]="'ess.profile.phone' | translate" [(ngModel)]="contactPhone" [ngModelOptions]="{ standalone: true }" />
                  <gl-input [label]="'ess.profile.mobile' | translate" [(ngModel)]="contactMobile" [ngModelOptions]="{ standalone: true }" />
                  <gl-input [label]="'ess.profile.personalEmail' | translate" type="email" [(ngModel)]="contactPersonalEmail" [ngModelOptions]="{ standalone: true }" />
                  <gl-input [label]="'ess.profile.workEmail' | translate" type="email" [(ngModel)]="contactWorkEmail" [ngModelOptions]="{ standalone: true }" />
                  <gl-input [label]="'common.address' | translate" [(ngModel)]="contactAddressLine" [ngModelOptions]="{ standalone: true }" />
                  <gl-input [label]="'common.city' | translate" [(ngModel)]="contactCity" [ngModelOptions]="{ standalone: true }" />
                  <gl-input [label]="'common.country' | translate" [(ngModel)]="contactCountry" [ngModelOptions]="{ standalone: true }" />
                </div>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="savingContact()" (pressed)="saveContact()">{{ 'ess.profile.saveContact' | translate }}</gl-button>
                </div>
              </form>
            </section>
          </div>
        }

        <!-- Documents & Contracts -->
        @if (activeTab() === 'documents') {
          <div class="master-data-page__grid master-data-page__grid--even">
            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'ess.documents.title' | translate }}</h2>
                <label class="master-data-page__field">
                  {{ 'common.type' | translate }}
                  <select class="master-data-page__select" [ngModel]="docTypeFilter()" (ngModelChange)="onDocTypeFilterChange($event)">
                    <option [ngValue]="null">{{ 'ess.common.allTypes' | translate }}</option>
                    @for (t of documentTypeOptions(); track t.value) {
                      <option [ngValue]="t.value">{{ t.label }}</option>
                    }
                  </select>
                </label>
              </div>
              @if (documents().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.documents.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'common.type' | translate }}</th><th>{{ 'ess.common.number' | translate }}</th><th>{{ 'ess.documents.expiry' | translate }}</th><th>{{ 'ess.documents.verification' | translate }}</th></tr></thead>
                    <tbody>
                      @for (d of documents(); track d.id) {
                        <tr><td>{{ documentTypeLabel(d.documentType) }}</td><td>{{ d.documentNumber ?? '—' }}</td><td>{{ d.expiryDate ?? '—' }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(d.verificationStatus)">{{ verificationStatusLabel(d.verificationStatus) }}</span></td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
              @if (docTotalCount() > 0) {
                <div class="master-data-page__pager">
                  <gl-button variant="secondary" [disabled]="docPageNumber() === 1" (pressed)="pageDocs(-1)">{{ 'common.previous' | translate }}</gl-button>
                  <span class="master-data-page__pager-label">{{ translate.instant('common.pageOf', { page: docPageNumber(), total: docTotalPages() }) }}</span>
                  <gl-button variant="secondary" [disabled]="docPageNumber() >= docTotalPages()" (pressed)="pageDocs(1)">{{ 'common.next' | translate }}</gl-button>
                </div>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.documents.contractsTitle' | translate }}</h2>
              @if (contracts().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.documents.contractsEmpty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.common.number' | translate }}</th><th>{{ 'common.type' | translate }}</th><th>{{ 'ess.documents.start' | translate }}</th><th>{{ 'ess.documents.end' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                    <tbody>
                      @for (c of contracts(); track c.id) {
                        <tr><td class="master-data-page__code">{{ c.contractNumber }}</td><td>{{ contractTypeLabel(c.contractType) }}</td><td>{{ c.startDate }}</td><td>{{ c.endDate ?? '—' }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(c.status)">{{ contractStatusLabel(c.status) }}</span></td></tr>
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
          <div class="master-data-page__stack">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.attendance.title' | translate }}</h2>
              <div class="ess-filters">
                <gl-input type="date" [label]="'ess.common.from' | translate" [(ngModel)]="attDateFrom" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                <gl-input type="date" [label]="'ess.common.to' | translate" [(ngModel)]="attDateTo" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                <label class="master-data-page__toggle">
                  <input type="checkbox" [(ngModel)]="attExceptionsOnly" [ngModelOptions]="{ standalone: true }" />
                  {{ 'ess.attendance.exceptionsOnly' | translate }}
                </label>
                <gl-button [disabled]="!attDateFrom || !attDateTo" (pressed)="loadAttendance()">{{ 'ess.attendance.load' | translate }}</gl-button>
              </div>
              @if (attendance().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.attendance.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.common.date' | translate }}</th><th>{{ 'ess.attendance.shift' | translate }}</th><th>{{ 'ess.attendance.checkIn' | translate }}</th><th>{{ 'ess.attendance.checkOut' | translate }}</th><th>{{ 'ess.attendance.workedMinutes' | translate }}</th><th>{{ 'ess.attendance.lateMinutes' | translate }}</th></tr></thead>
                    <tbody>
                      @for (a of attendance(); track a.id) {
                        <tr><td>{{ a.attendanceDate }}</td><td>{{ a.shiftName ?? '—' }}</td><td>{{ (a.checkInAt | date: 'HH:mm') ?? '—' }}</td><td>{{ (a.checkOutAt | date: 'HH:mm') ?? '—' }}</td><td>{{ a.workingMinutes }}</td><td>{{ a.lateMinutes }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>

          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.attendance.correctionTitle' | translate }}</h2>
              <form (ngSubmit)="submitCorrection()" class="master-data-page__form">
                <gl-input type="date" [label]="'ess.attendance.correctionDate' | translate" [(ngModel)]="correctionDate" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                <label class="master-data-page__field">
                  {{ 'ess.attendance.adjustmentType' | translate }}
                  <select class="master-data-page__select" [(ngModel)]="correctionType" [ngModelOptions]="{ standalone: true }">
                    @for (t of adjustmentTypeOptions(); track t.value) { <option [ngValue]="t.value">{{ t.label }}</option> }
                  </select>
                </label>
                <div class="ess-fields">
                  <gl-input type="time" [label]="'ess.attendance.requestedCheckIn' | translate" [(ngModel)]="correctionCheckIn" [ngModelOptions]="{ standalone: true }" />
                  <gl-input type="time" [label]="'ess.attendance.requestedCheckOut' | translate" [(ngModel)]="correctionCheckOut" [ngModelOptions]="{ standalone: true }" />
                </div>
                <gl-input [multiline]="true" [label]="'ess.common.reason' | translate" [(ngModel)]="correctionReason" [ngModelOptions]="{ standalone: true }" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingCorrection()" [disabled]="!correctionDate || !correctionReason" (pressed)="submitCorrection()">
                    {{ 'ess.attendance.submitCorrection' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'ess.attendance.correctionsTitle' | translate }}</h2>
                <label class="master-data-page__field">
                  {{ 'common.status' | translate }}
                  <select class="master-data-page__select" [ngModel]="correctionStatusFilter()" (ngModelChange)="onCorrectionStatusChange($event)">
                    <option [ngValue]="null">{{ 'ess.common.allStatuses' | translate }}</option>
                    @for (s of correctionStatusOptions(); track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                  </select>
                </label>
              </div>
              @if (corrections().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.attendance.correctionsEmpty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.common.date' | translate }}</th><th>{{ 'common.type' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                    <tbody>
                      @for (c of corrections(); track c.id) {
                        <tr><td>{{ c.attendanceDate }}</td><td>{{ adjustmentTypeLabel(c.adjustmentType) }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(c.status)">{{ correctionStatusLabel(c.status) }}</span></td></tr>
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
          <div class="master-data-page__grid master-data-page__grid--even">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.roster.periodTitle' | translate }}</h2>
              <label class="master-data-page__field">
                {{ 'ess.roster.period' | translate }}
                <select class="master-data-page__select" [ngModel]="selectedPeriodId()" (ngModelChange)="onPeriodChange($event)">
                  <option [ngValue]="null">{{ 'ess.roster.selectPeriod' | translate }}</option>
                  @for (p of rosterPeriods(); track p.id) {
                    <option [ngValue]="p.id">{{ p.periodStart }} → {{ p.periodEnd }} ({{ rosterPeriodStatusLabel(p.status) }})</option>
                  }
                </select>
              </label>

              <h2 class="master-data-page__card-title">{{ 'ess.roster.myShiftsTitle' | translate }}</h2>
              @if (myRosterEntries().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.roster.myShiftsEmpty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.common.date' | translate }}</th><th>{{ 'ess.attendance.shift' | translate }}</th><th>{{ 'ess.roster.notes' | translate }}</th></tr></thead>
                    <tbody>
                      @for (e of myRosterEntries(); track e.id) {
                        <tr><td>{{ e.entryDate }}</td><td>{{ e.shiftName }}</td><td>{{ e.notes ?? '—' }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.roster.openShiftsTitle' | translate }}</h2>
              <gl-input [multiline]="true" [label]="'ess.roster.claimReason' | translate" [(ngModel)]="claimReasonInput" [ngModelOptions]="{ standalone: true }" [placeholder]="'ess.common.optional' | translate" />
              @if (openShifts().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.roster.openShiftsEmpty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.common.date' | translate }}</th><th>{{ 'ess.attendance.shift' | translate }}</th><th></th></tr></thead>
                    <tbody>
                      @for (e of openShifts(); track e.id) {
                        <tr><td>{{ e.entryDate }}</td><td>{{ e.shiftName }}</td><td><gl-button variant="ghost" [loading]="claimingId() === e.id" (pressed)="claimShift(e)">{{ 'ess.roster.claim' | translate }}</gl-button></td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>

          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.roster.swapTitle' | translate }}</h2>
              <form (ngSubmit)="createSwap()" class="master-data-page__form">
                <label class="master-data-page__field">
                  <span class="master-data-page__required">{{ 'ess.roster.myShiftToOffer' | translate }}</span>
                  <select class="master-data-page__select" [(ngModel)]="swapRequesterEntryId" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">{{ 'ess.roster.selectMyShift' | translate }}</option>
                    @for (e of myRosterEntries(); track e.id) {
                      <option [ngValue]="e.id">{{ e.entryDate }} — {{ e.shiftName }}</option>
                    }
                  </select>
                </label>
                <label class="master-data-page__field">
                  <span class="master-data-page__required">{{ 'ess.roster.targetColleague' | translate }}</span>
                  <select class="master-data-page__select" [(ngModel)]="swapTargetEmployeeId" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">{{ 'ess.roster.selectColleague' | translate }}</option>
                    @for (e of employees(); track e.id) { <option [ngValue]="e.id">{{ e.fullName }}</option> }
                  </select>
                </label>
                <gl-input [label]="'ess.roster.colleagueEntryId' | translate" [(ngModel)]="swapTargetEntryId" [ngModelOptions]="{ standalone: true }" placeholder="GUID" />
                <gl-input [multiline]="true" [label]="'ess.common.reason' | translate" [(ngModel)]="swapReason" [ngModelOptions]="{ standalone: true }" [placeholder]="'ess.common.optional' | translate" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingSwap()" [disabled]="!swapRequesterEntryId || !swapTargetEmployeeId || !swapTargetEntryId" (pressed)="createSwap()">
                    {{ 'ess.roster.requestSwap' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.roster.mySwapsTitle' | translate }}</h2>
              @if (shiftSwapRequests().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.roster.mySwapsEmpty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'common.type' | translate }}</th><th>{{ 'ess.roster.myShift' | translate }}</th><th>{{ 'ess.roster.target' | translate }}</th><th>{{ 'common.status' | translate }}</th><th></th></tr></thead>
                    <tbody>
                      @for (r of shiftSwapRequests(); track r.id) {
                        <tr>
                          <td>{{ shiftSwapTypeLabel(r.type) }}</td>
                          <td>{{ r.requesterEntryDate }} — {{ r.requesterShiftName }}</td>
                          <td>{{ r.targetEmployeeName }}</td>
                          <td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(r.status)">{{ shiftSwapStatusLabel(r.status) }}</span></td>
                          <td>
                            @if (r.status === 'Pending') {
                              <gl-button variant="ghost" (pressed)="cancelSwap(r)">{{ 'common.cancel' | translate }}</gl-button>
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
              <h2 class="master-data-page__card-title">{{ 'ess.leave.balancesTitle' | translate }}</h2>
              @if (leaveBalances().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.leave.balancesEmpty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.leave.leaveType' | translate }}</th><th>{{ 'ess.leave.year' | translate }}</th><th>{{ 'ess.leave.remaining' | translate }}</th></tr></thead>
                    <tbody>
                      @for (b of leaveBalances(); track b.id) {
                        <tr><td>{{ b.leaveTypeName }}</td><td>{{ b.policyYear }}</td><td>{{ b.remainingBalance }}</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }

              <h2 class="master-data-page__card-title">{{ 'ess.leave.requestTitle' | translate }}</h2>
              <form (ngSubmit)="createLeaveRequest()" class="master-data-page__form">
                <label class="master-data-page__field">
                  <span class="master-data-page__required">{{ 'ess.leave.leaveType' | translate }}</span>
                  <select class="master-data-page__select" [(ngModel)]="leaveTypeId" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">{{ 'ess.leave.selectLeaveType' | translate }}</option>
                    @for (t of leaveTypes(); track t.id) { <option [ngValue]="t.id">{{ t.name }}</option> }
                  </select>
                </label>
                <div class="employee-detail__row">
                  <gl-input type="date" [label]="'ess.leave.startDate' | translate" [(ngModel)]="leaveStartDate" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                  <gl-input type="date" [label]="'ess.leave.endDate' | translate" [(ngModel)]="leaveEndDate" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                </div>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [(ngModel)]="leaveIsHalfDay" [ngModelOptions]="{ standalone: true }" />
                  {{ 'ess.leave.halfDay' | translate }}
                </label>
                <gl-input [multiline]="true" [label]="'ess.common.reason' | translate" [(ngModel)]="leaveReason" [ngModelOptions]="{ standalone: true }" [placeholder]="'ess.common.optional' | translate" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingLeave()" [disabled]="!leaveTypeId || !leaveStartDate || !leaveEndDate" (pressed)="createLeaveRequest()">
                    {{ 'ess.leave.submitRequest' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'ess.leave.myRequestsTitle' | translate }}</h2>
                <label class="master-data-page__field">
                  {{ 'common.status' | translate }}
                  <select class="master-data-page__select" [ngModel]="leaveStatusFilter()" (ngModelChange)="onLeaveStatusChange($event)">
                    <option [ngValue]="null">{{ 'ess.common.allStatuses' | translate }}</option>
                    @for (s of leaveRequestStatusOptions(); track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                  </select>
                </label>
              </div>
              @if (leaveRequests().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.leave.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'common.type' | translate }}</th><th>{{ 'ess.common.from' | translate }}</th><th>{{ 'ess.common.to' | translate }}</th><th>{{ 'ess.leave.days' | translate }}</th><th>{{ 'common.status' | translate }}</th><th></th></tr></thead>
                    <tbody>
                      @for (r of leaveRequests(); track r.id) {
                        <tr>
                          <td>{{ r.leaveTypeName }}</td><td>{{ r.startDate }}</td><td>{{ r.endDate }}</td><td>{{ r.totalDays }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(r.status)">{{ leaveRequestStatusLabel(r.status) }}</span></td>
                          <td>@if (r.status === 'Pending' || r.status === 'Draft') { <gl-button variant="ghost" (pressed)="cancelLeaveRequest(r)">{{ 'common.cancel' | translate }}</gl-button> }</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
              @if (leaveTotalCount() > 0) {
                <div class="master-data-page__pager">
                  <gl-button variant="secondary" [disabled]="leavePageNumber() === 1" (pressed)="pageLeave(-1)">{{ 'common.previous' | translate }}</gl-button>
                  <span class="master-data-page__pager-label">{{ translate.instant('common.pageOf', { page: leavePageNumber(), total: leaveTotalPages() }) }}</span>
                  <gl-button variant="secondary" [disabled]="leavePageNumber() >= leaveTotalPages()" (pressed)="pageLeave(1)">{{ 'common.next' | translate }}</gl-button>
                </div>
              }
            </section>
          </div>
        }

        <!-- Overtime -->
        @if (activeTab() === 'overtime') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.overtime.requestTitle' | translate }}</h2>
              <form (ngSubmit)="createOvertime()" class="master-data-page__form">
                <label class="master-data-page__field">
                  {{ 'common.type' | translate }}
                  <select class="master-data-page__select" [(ngModel)]="overtimeType" [ngModelOptions]="{ standalone: true }">
                    @for (t of overtimeTypeOptions(); track t.value) { <option [ngValue]="t.value">{{ t.label }}</option> }
                  </select>
                </label>
                <gl-input type="date" [label]="'ess.overtime.date' | translate" [(ngModel)]="overtimeDate" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                <gl-input [label]="'ess.overtime.hours' | translate" type="number" [(ngModel)]="overtimeHours" [ngModelOptions]="{ standalone: true }" />
                <gl-input [multiline]="true" [label]="'ess.common.reason' | translate" [(ngModel)]="overtimeReason" [ngModelOptions]="{ standalone: true }" [placeholder]="'ess.common.optional' | translate" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingOvertime()" [disabled]="!overtimeDate || overtimeHours <= 0" (pressed)="createOvertime()">
                    {{ 'ess.overtime.submitRequest' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.overtime.myRequestsTitle' | translate }}</h2>
              @if (overtimeRequests().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.overtime.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'common.type' | translate }}</th><th>{{ 'ess.common.date' | translate }}</th><th>{{ 'ess.overtime.hours' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                    <tbody>
                      @for (o of overtimeRequests(); track o.id) {
                        <tr><td>{{ overtimeTypeLabel(o.type) }}</td><td>{{ o.overtimeDate }}</td><td>{{ o.requestedHours }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(o.status)">{{ overtimeStatusLabel(o.status) }}</span></td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <!-- Resignation -->
        @if (activeTab() === 'resignation') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.resignation.requestTitle' | translate }}</h2>
              <form (ngSubmit)="createResignation()" class="master-data-page__form">
                <gl-input
                  type="date"
                  [label]="'ess.resignation.lastWorkingDate' | translate"
                  [(ngModel)]="resignationLastWorkingDate"
                  [ngModelOptions]="{ standalone: true }"
                  placeholder="YYYY-MM-DD"
                />
                <gl-input [multiline]="true"
                  [label]="'ess.common.reason' | translate"
                  [(ngModel)]="resignationReason"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'ess.common.optional' | translate"
                />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingResignation()" [disabled]="!resignationLastWorkingDate" (pressed)="createResignation()">
                    {{ 'ess.resignation.submitRequest' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.resignation.myRequestsTitle' | translate }}</h2>
              @if (resignationRequests().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.resignation.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>{{ 'ess.resignation.lastWorkingDate' | translate }}</th>
                        <th>{{ 'ess.common.reason' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th>{{ 'ess.resignation.decisionComments' | translate }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (r of resignationRequests(); track r.id) {
                        <tr>
                          <td>{{ r.requestedLastWorkingDate }}</td>
                          <td>{{ r.reason ?? '—' }}</td>
                          <td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(r.status)">{{ resignationStatusLabel(r.status) }}</span></td>
                          <td>{{ r.decisionComments ?? '—' }}</td>
                        </tr>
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
            <section class="master-data-page__card master-data-page__card--full">
              <h2 class="master-data-page__card-title">{{ 'ess.payslips.title' | translate }}</h2>
              @if (payslips().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.payslips.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.payslips.gross' | translate }}</th><th>{{ 'ess.payslips.deductions' | translate }}</th><th>{{ 'ess.payslips.netPay' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                    <tbody>
                      @for (p of payslips(); track p.id) {
                        <tr><td>{{ p.grossEarnings }}</td><td>{{ p.totalDeductions }}</td><td>{{ p.netPay }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(p.status)">{{ payslipStatusLabel(p.status) }}</span></td></tr>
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
          <div class="master-data-page__grid master-data-page__grid--even">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.benefits.enrollmentsTitle' | translate }}</h2>
              @if (benefits().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.benefits.enrollmentsEmpty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.benefits.plan' | translate }}</th><th>{{ 'ess.benefits.effectiveFrom' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                    <tbody>
                      @for (b of benefits(); track b.id) {
                        <tr><td>{{ b.benefitPlanName }}</td><td>{{ b.effectiveFrom }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(b.status)">{{ benefitStatusLabel(b.status) }}</span></td></tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'ess.benefits.dependentsTitle' | translate }}</h2>
              @if (dependents().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.benefits.dependentsEmpty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'common.name' | translate }}</th><th>{{ 'ess.benefits.relationship' | translate }}</th><th>{{ 'ess.benefits.dateOfBirth' | translate }}</th></tr></thead>
                    <tbody>
                      @for (d of dependents(); track d.id) {
                        <tr><td>{{ d.fullName }}</td><td>{{ dependentRelationshipLabel(d.relationship) }}</td><td>{{ d.dateOfBirth ?? '—' }}</td></tr>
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
            <section class="master-data-page__card master-data-page__card--full">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'ess.loans.title' | translate }}</h2>
                <label class="master-data-page__field">
                  {{ 'common.status' | translate }}
                  <select class="master-data-page__select" [ngModel]="loanStatusFilter()" (ngModelChange)="onLoanStatusChange($event)">
                    <option [ngValue]="null">{{ 'ess.common.allStatuses' | translate }}</option>
                    @for (s of loanStatusOptions(); track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                  </select>
                </label>
              </div>
              @if (loans().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.loans.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'common.type' | translate }}</th><th>{{ 'ess.loans.principal' | translate }}</th><th>{{ 'ess.loans.balance' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                    <tbody>
                      @for (l of loans(); track l.id) {
                        <tr><td>{{ loanTypeLabel(l.loanType) }}</td><td>{{ l.principal }}</td><td>{{ l.balance }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(l.status)">{{ loanStatusLabel(l.status) }}</span></td></tr>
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
              <h2 class="master-data-page__card-title">{{ 'ess.expenses.newClaimTitle' | translate }}</h2>
              <form (ngSubmit)="createExpenseClaim()" class="master-data-page__form">
                <gl-input [label]="'ess.common.currency' | translate" [(ngModel)]="expenseCurrency" [ngModelOptions]="{ standalone: true }" placeholder="e.g. USD" />
                <label class="master-data-page__field">
                  {{ 'ess.expenses.costCenterOptional' | translate }}
                  <select class="master-data-page__select" [(ngModel)]="expenseCostCenterId" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">{{ 'ess.common.none' | translate }}</option>
                    @for (c of costCenters(); track c.id) { <option [ngValue]="c.id">{{ c.name }}</option> }
                  </select>
                </label>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingExpenseClaim()" [disabled]="!expenseCurrency" (pressed)="createExpenseClaim()">{{ 'ess.expenses.createClaim' | translate }}</gl-button>
                </div>
              </form>

              <h2 class="master-data-page__card-title">{{ 'ess.expenses.addLineTitle' | translate }}</h2>
              <form (ngSubmit)="addExpenseLine()" class="master-data-page__form">
                <label class="master-data-page__field">
                  <span class="master-data-page__required">{{ 'ess.expenses.claim' | translate }}</span>
                  <select class="master-data-page__select" [(ngModel)]="expenseLineClaimId" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">{{ 'ess.expenses.selectDraftClaim' | translate }}</option>
                    @for (c of draftExpenseClaims(); track c.id) { <option [ngValue]="c.id">{{ c.claimNumber }}</option> }
                  </select>
                </label>
                <label class="master-data-page__field">
                  {{ 'ess.common.category' | translate }}
                  <select class="master-data-page__select" [(ngModel)]="expenseLineCategory" [ngModelOptions]="{ standalone: true }">
                    @for (c of expenseCategoryOptions(); track c.value) { <option [ngValue]="c.value">{{ c.label }}</option> }
                  </select>
                </label>
                <gl-input [label]="'ess.expenses.amount' | translate" type="number" [(ngModel)]="expenseLineAmount" [ngModelOptions]="{ standalone: true }" />
                <gl-input [label]="'ess.common.currency' | translate" [(ngModel)]="expenseLineCurrency" [ngModelOptions]="{ standalone: true }" placeholder="e.g. USD" />
                <gl-input [multiline]="true" [label]="'ess.common.description' | translate" [(ngModel)]="expenseLineDescription" [ngModelOptions]="{ standalone: true }" [placeholder]="'ess.common.optional' | translate" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingExpenseLine()" [disabled]="!expenseLineClaimId || expenseLineAmount <= 0 || !expenseLineCurrency" (pressed)="addExpenseLine()">
                    {{ 'ess.expenses.addLine' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'ess.expenses.myClaimsTitle' | translate }}</h2>
                <label class="master-data-page__field">
                  {{ 'common.status' | translate }}
                  <select class="master-data-page__select" [ngModel]="expenseStatusFilter()" (ngModelChange)="onExpenseStatusChange($event)">
                    <option [ngValue]="null">{{ 'ess.common.allStatuses' | translate }}</option>
                    @for (s of expenseClaimStatusOptions(); track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                  </select>
                </label>
              </div>
              @if (expenseClaims().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.expenses.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.common.number' | translate }}</th><th>{{ 'ess.expenses.total' | translate }}</th><th>{{ 'common.status' | translate }}</th><th></th></tr></thead>
                    <tbody>
                      @for (c of expenseClaims(); track c.id) {
                        <tr>
                          <td class="master-data-page__code">{{ c.claimNumber }}</td><td>{{ c.totalAmount }} {{ c.currency }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(c.status)">{{ expenseClaimStatusLabel(c.status) }}</span></td>
                          <td>@if (c.status === 'Draft') { <gl-button variant="ghost" (pressed)="submitExpenseClaim(c)">{{ 'ess.expenses.submit' | translate }}</gl-button> }</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
              @if (expenseTotalCount() > 0) {
                <div class="master-data-page__pager">
                  <gl-button variant="secondary" [disabled]="expensePageNumber() === 1" (pressed)="pageExpenses(-1)">{{ 'common.previous' | translate }}</gl-button>
                  <span class="master-data-page__pager-label">{{ translate.instant('common.pageOf', { page: expensePageNumber(), total: expenseTotalPages() }) }}</span>
                  <gl-button variant="secondary" [disabled]="expensePageNumber() >= expenseTotalPages()" (pressed)="pageExpenses(1)">{{ 'common.next' | translate }}</gl-button>
                </div>
              }
            </section>
          </div>
        }

        <!-- Training -->
        @if (activeTab() === 'training') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card master-data-page__card--full">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'ess.training.title' | translate }}</h2>
                <label class="master-data-page__field">
                  {{ 'common.status' | translate }}
                  <select class="master-data-page__select" [ngModel]="trainingStatusFilter()" (ngModelChange)="onTrainingStatusChange($event)">
                    <option [ngValue]="null">{{ 'ess.common.allStatuses' | translate }}</option>
                    @for (s of trainingStatusOptions(); track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                  </select>
                </label>
              </div>
              @if (trainingEnrollments().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.training.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.training.course' | translate }}</th><th>{{ 'ess.training.enrolled' | translate }}</th><th>{{ 'ess.training.completion' | translate }}</th><th>{{ 'ess.training.score' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                    <tbody>
                      @for (t of trainingEnrollments(); track t.id) {
                        <tr><td>{{ t.courseName }}</td><td>{{ t.enrolledAt.substring(0, 10) }}</td><td>{{ t.completionDate ?? '—' }}</td><td>{{ t.score ?? '—' }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(t.status)">{{ trainingStatusLabel(t.status) }}</span></td></tr>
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
            <section class="master-data-page__card master-data-page__card--full">
              <h2 class="master-data-page__card-title">{{ 'ess.credentials.title' | translate }}</h2>
              @if (credentials().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.credentials.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.common.category' | translate }}</th><th>{{ 'ess.common.number' | translate }}</th><th>{{ 'ess.credentials.issuingAuthority' | translate }}</th><th>{{ 'ess.documents.expiry' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                    <tbody>
                      @for (c of credentials(); track c.id) {
                        <tr><td>{{ credentialCategoryLabel(c.category) }}</td><td>{{ c.credentialNumber }}</td><td>{{ c.issuingAuthority }}</td><td>{{ c.expiryDate ?? '—' }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(c.status)">{{ credentialStatusLabel(c.status) }}</span></td></tr>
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
            <section class="master-data-page__card master-data-page__card--full">
              <h2 class="master-data-page__card-title">{{ 'ess.goals.title' | translate }}</h2>
              @if (goals().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.goals.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.goals.description' | translate }}</th><th>{{ 'ess.goals.due' | translate }}</th><th>{{ 'ess.goals.progress' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                    <tbody>
                      @for (g of goals(); track g.id) {
                        <tr><td>{{ g.description }}</td><td>{{ g.dueDate }}</td><td>{{ g.progressPercent }}%</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(g.status)">{{ goalStatusLabel(g.status) }}</span></td></tr>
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
            @if (pendingSelfAssessmentReview(); as pending) {
              <section class="master-data-page__card master-data-page__card--full">
                <h2 class="master-data-page__card-title">{{ 'ess.performance.selfAssessmentTitle' | translate: { cycle: pending.cycleName } }}</h2>
                <form (ngSubmit)="submitSelfAssessment(pending.id)" class="master-data-page__form">
                  <div class="eval-page__row">
                    <gl-input
                      type="number"
                      [label]="'performanceReviews.ratings.goalsScoreLabel' | translate"
                      [(ngModel)]="selfGoalsScore"
                      [ngModelOptions]="{ standalone: true }"
                    />
                    <gl-input
                      type="number"
                      [label]="'performanceReviews.ratings.competenciesScoreLabel' | translate"
                      [(ngModel)]="selfCompetenciesScore"
                      [ngModelOptions]="{ standalone: true }"
                    />
                  </div>
                  <div class="eval-page__row">
                    <gl-input
                      type="number"
                      [label]="'performanceReviews.ratings.behaviorScoreLabel' | translate"
                      [(ngModel)]="selfBehaviorScore"
                      [ngModelOptions]="{ standalone: true }"
                    />
                    <gl-input
                      type="number"
                      [label]="'performanceReviews.ratings.attendanceScoreLabel' | translate"
                      [(ngModel)]="selfAttendanceScore"
                      [ngModelOptions]="{ standalone: true }"
                    />
                  </div>
                  <gl-input [multiline]="true"
                    [label]="'ess.performance.selfAssessmentComments' | translate"
                    [(ngModel)]="selfAssessmentComments"
                    [ngModelOptions]="{ standalone: true }"
                    [placeholder]="'ess.common.optional' | translate"
                  />
                  <div class="master-data-page__form-actions">
                    <gl-button [loading]="submittingSelfAssessment()" (pressed)="submitSelfAssessment(pending.id)">
                      {{ 'ess.performance.submitSelfAssessment' | translate }}
                    </gl-button>
                  </div>
                </form>
              </section>
            }

            <section class="master-data-page__card master-data-page__card--full">
              <h2 class="master-data-page__card-title">{{ 'ess.performance.title' | translate }}</h2>
              @if (performanceReviews().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.performance.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.performance.cycle' | translate }}</th><th>{{ 'common.type' | translate }}</th><th>{{ 'ess.performance.reviewer' | translate }}</th><th>{{ 'ess.performance.overallScore' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                    <tbody>
                      @for (r of performanceReviews(); track r.id) {
                        <tr><td>{{ r.cycleName }}</td><td>{{ performanceReviewTypeLabel(r.reviewType) }}</td><td>{{ r.reviewerName }}</td><td>{{ r.overallScore ?? '—' }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(r.status)">{{ performanceReviewStatusLabel(r.status) }}</span></td></tr>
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
            <section class="master-data-page__card master-data-page__card--full">
              <h2 class="master-data-page__card-title">{{ 'ess.letters.title' | translate }}</h2>
              @if (letters().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.letters.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.common.number' | translate }}</th><th>{{ 'common.type' | translate }}</th><th>{{ 'ess.letters.generated' | translate }}</th></tr></thead>
                    <tbody>
                      @for (l of letters(); track l.id) {
                        <tr><td class="master-data-page__code">{{ l.letterNumber }}</td><td>{{ letterTypeLabel(l.letterType) }}</td><td>{{ l.createdAt.substring(0, 10) }}</td></tr>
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
            <section class="master-data-page__card master-data-page__card--full">
              <h2 class="master-data-page__card-title">{{ 'ess.surveys.openTitle' | translate }}</h2>
              @if (activeSurveys().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.surveys.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.surveys.surveyTitle' | translate }}</th><th>{{ 'common.type' | translate }}</th><th>{{ 'ess.surveys.anonymous' | translate }}</th><th>{{ 'ess.surveys.closes' | translate }}</th><th></th></tr></thead>
                    <tbody>
                      @for (s of activeSurveys(); track s.id) {
                        <tr>
                          <td>{{ s.title }}</td>
                          <td>{{ surveyTypeLabel(s.surveyType) }}</td>
                          <td>{{ (s.isAnonymous ? 'ess.common.yes' : 'ess.common.no') | translate }}</td>
                          <td>{{ s.closesAt ? s.closesAt.substring(0, 10) : '—' }}</td>
                          <td><gl-button variant="ghost" (pressed)="selectSurvey(s)">{{ 'ess.surveys.respond' | translate }}</gl-button></td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }

              @if (loadingSurveyDetail()) {
                <p class="master-data-page__empty">{{ 'ess.surveys.loadingQuestions' | translate }}</p>
              }

              @if (surveyDetailUnavailable()) {
                <p class="master-data-page__empty">
                  {{ 'ess.surveys.unavailable' | translate }}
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
                          <option [ngValue]="null">{{ 'ess.surveys.selectRating' | translate }}</option>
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
                          <option [ngValue]="null">{{ 'ess.common.select' | translate }}</option>
                          <option [ngValue]="'Yes'">{{ 'ess.common.yes' | translate }}</option>
                          <option [ngValue]="'No'">{{ 'ess.common.no' | translate }}</option>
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
                  <div class="master-data-page__form-actions">
                    <gl-button type="button" variant="secondary" (pressed)="cancelSurveyResponse()">{{ 'common.cancel' | translate }}</gl-button>
                    <gl-button [loading]="submittingSurveyResponse()" [disabled]="!canSubmitSurveyResponse()" (pressed)="submitSurveyResponse()">
                      {{ 'ess.surveys.submitResponse' | translate }}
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
              <h2 class="master-data-page__card-title">{{ 'ess.tickets.submitTitle' | translate }}</h2>
              <form (ngSubmit)="submitTicket()" class="master-data-page__form">
                <label class="master-data-page__field">
                  {{ 'ess.common.category' | translate }}
                  <select class="master-data-page__select" [(ngModel)]="ticketCategory" [ngModelOptions]="{ standalone: true }">
                    @for (c of ticketCategoryOptions(); track c.value) { <option [ngValue]="c.value">{{ c.label }}</option> }
                  </select>
                </label>
                <label class="master-data-page__field">
                  {{ 'ess.tickets.priority' | translate }}
                  <select class="master-data-page__select" [(ngModel)]="ticketPriority" [ngModelOptions]="{ standalone: true }">
                    @for (p of ticketPriorityOptions(); track p.value) { <option [ngValue]="p.value">{{ p.label }}</option> }
                  </select>
                </label>
                <gl-input [label]="'ess.tickets.subject' | translate" [(ngModel)]="ticketSubject" [ngModelOptions]="{ standalone: true }" />
                <gl-input [multiline]="true" [label]="'ess.common.description' | translate" [(ngModel)]="ticketDescription" [ngModelOptions]="{ standalone: true }" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="submittingTicket()" [disabled]="!ticketSubject || !ticketDescription" (pressed)="submitTicket()">
                    {{ 'ess.tickets.submitTicket' | translate }}
                  </gl-button>
                </div>
              </form>

              @if (selectedTicket(); as t) {
                <h2 class="master-data-page__card-title">
                  {{ t.ticketNumber }} —
                  <span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(t.status)">{{ ticketStatusLabel(t.status) }}</span>
                </h2>
                <p class="master-data-page__meta">{{ ticketCategoryLabel(t.category) }} · {{ ticketPriorityLabel(t.priority) }} · {{ 'ess.tickets.due' | translate }} {{ t.dueBy }}</p>
                <p>{{ t.description }}</p>
                @if (t.resolutionNotes) { <p>{{ 'ess.tickets.resolution' | translate }}: {{ t.resolutionNotes }}</p> }
                <form (ngSubmit)="addTicketComment(t)" class="master-data-page__form">
                  <gl-input [multiline]="true" [label]="'ess.tickets.addComment' | translate" [(ngModel)]="newTicketCommentInput" [ngModelOptions]="{ standalone: true }" />
                  <div class="master-data-page__form-actions">
                    <gl-button [loading]="addingTicketComment()" [disabled]="!newTicketCommentInput" (pressed)="addTicketComment(t)">{{ 'ess.tickets.addComment' | translate }}</gl-button>
                  </div>
                </form>
              }
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'ess.tickets.myTicketsTitle' | translate }}</h2>
                <label class="master-data-page__field">
                  {{ 'common.status' | translate }}
                  <select class="master-data-page__select" [ngModel]="ticketStatusFilter()" (ngModelChange)="onTicketStatusChange($event)">
                    <option [ngValue]="null">{{ 'ess.common.allStatuses' | translate }}</option>
                    @for (s of ticketStatusOptions(); track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                  </select>
                </label>
              </div>
              @if (tickets().length === 0) {
                <p class="master-data-page__empty">{{ 'ess.tickets.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>{{ 'ess.common.number' | translate }}</th><th>{{ 'ess.tickets.subject' | translate }}</th><th>{{ 'common.status' | translate }}</th></tr></thead>
                    <tbody>
                      @for (t of tickets(); track t.id) {
                        <tr (click)="openTicket(t)" class="master-data-page__row">
                          <td class="master-data-page__code">{{ t.ticketNumber }}</td><td>{{ t.subject }}</td><td><span class="ess-hero__badge" [class]="'ess-hero__badge--' + badgeTone(t.status)">{{ ticketStatusLabel(t.status) }}</span></td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
              @if (ticketTotalCount() > 0) {
                <div class="master-data-page__pager">
                  <gl-button variant="secondary" [disabled]="ticketPageNumber() === 1" (pressed)="pageTickets(-1)">{{ 'common.previous' | translate }}</gl-button>
                  <span class="master-data-page__pager-label">{{ translate.instant('common.pageOf', { page: ticketPageNumber(), total: ticketTotalPages() }) }}</span>
                  <gl-button variant="secondary" [disabled]="ticketPageNumber() >= ticketTotalPages()" (pressed)="pageTickets(1)">{{ 'common.next' | translate }}</gl-button>
                </div>
              }
            </section>
          </div>
        }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './ess.page.scss',
})
export class EssPage {
  private readonly essService = inject(EssService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly tabGroups = TAB_GROUPS;
  protected readonly activeTab = signal<EssTab>('profile');
  protected readonly activeGroup = computed(() => TAB_GROUPS.find((g) => g.tabs.includes(this.activeTab())) ?? TAB_GROUPS[0]);
  protected readonly activeGroupTabs = computed(() => this.activeGroup().tabs.flatMap((id) => TABS.filter((t) => t.id === id)));
  private readonly loadedTabs = new Set<EssTab>();

  protected readonly documentTypeOptions = computed(() => {
    this.translate.currentLang();
    return DOCUMENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`documents.types.${t.translationKey}`) }));
  });
  protected readonly adjustmentTypeOptions = computed(() => {
    this.translate.currentLang();
    return ADJUSTMENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`attendanceAdjustments.types.${t.translationKey}`) }));
  });
  protected readonly correctionStatusOptions = computed(() => {
    this.translate.currentLang();
    return CORRECTION_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`attendanceAdjustments.statuses.${s.translationKey}`) }));
  });
  protected readonly leaveRequestStatusOptions = computed(() => {
    this.translate.currentLang();
    return LEAVE_REQUEST_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`leaveRequests.statuses.${s.translationKey}`) }));
  });
  protected readonly overtimeTypeOptions = computed(() => {
    this.translate.currentLang();
    return OVERTIME_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`overtime.types.${t.translationKey}`) }));
  });
  protected readonly loanStatusOptions = computed(() => {
    this.translate.currentLang();
    return LOAN_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`loans.statuses.${s.translationKey}`) }));
  });
  protected readonly expenseCategoryOptions = computed(() => {
    this.translate.currentLang();
    return EXPENSE_CATEGORIES.map((c) => ({ value: c.value, label: this.translate.instant(`expenseClaims.categories.${c.translationKey}`) }));
  });
  protected readonly expenseClaimStatusOptions = computed(() => {
    this.translate.currentLang();
    return EXPENSE_CLAIM_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`expenseClaims.statuses.${s.translationKey}`) }));
  });
  protected readonly trainingStatusOptions = computed(() => {
    this.translate.currentLang();
    return TRAINING_ENROLLMENT_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`training.sessions.enrollmentStatuses.${s.translationKey}`) }));
  });
  protected readonly ticketCategoryOptions = computed(() => {
    this.translate.currentLang();
    return TICKET_CATEGORIES.map((c) => ({ value: c.value, label: this.translate.instant(`hrTickets.categories.${c.translationKey}`) }));
  });
  protected readonly ticketPriorityOptions = computed(() => {
    this.translate.currentLang();
    return TICKET_PRIORITIES.map((p) => ({ value: p.value, label: this.translate.instant(`hrTickets.priorities.${p.translationKey}`) }));
  });
  protected readonly ticketStatusOptions = computed(() => {
    this.translate.currentLang();
    return TICKET_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`hrTickets.statuses.${s.translationKey}`) }));
  });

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
  protected readonly totalLeaveBalance = computed(() => this.leaveBalances().reduce((sum, b) => sum + b.remainingBalance, 0));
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

  // Resignation
  protected readonly resignationRequests = signal<ResignationRequest[]>([]);
  protected readonly submittingResignation = signal(false);
  protected resignationLastWorkingDate = '';
  protected resignationReason = '';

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
  protected readonly pendingSelfAssessmentReview = computed(() => this.performanceReviews().find((r) => r.status === 'SelfReview') ?? null);
  protected readonly submittingSelfAssessment = signal(false);
  protected selfGoalsScore = 3;
  protected selfCompetenciesScore = 3;
  protected selfBehaviorScore = 3;
  protected selfAttendanceScore = 3;
  protected selfAssessmentComments = '';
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

  protected readonly initials = computed(() => {
    const name = this.profile()?.fullName ?? '';
    const parts = name.trim().split(/\s+/).filter(Boolean);
    return (parts[0]?.[0] ?? '') + (parts[1]?.[0] ?? '');
  });

  constructor() {
    this.loadProfile();
    this.essService.listMyLeaveBalances(null, null).subscribe((balances) => this.leaveBalances.set([...balances]));
  }

  protected readonly badgeTone = statusBadgeTone;

  // ---- Enum/status display lookups: each maps a raw API string onto the same i18n namespace the
  // owning feature's own converted page already uses (see the comments on each imported enum array). ----

  protected documentTypeLabel(name: string): string {
    const match = DOCUMENT_TYPES.find((t) => t.name === name);
    return match ? this.translate.instant(`documents.types.${match.translationKey}`) : name;
  }

  protected verificationStatusLabel(name: string): string {
    const match = VERIFICATION_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`documents.verificationStatuses.${match.translationKey}`) : name;
  }

  protected contractTypeLabel(name: string): string {
    const match = CONTRACT_TYPES.find((t) => t.name === name);
    return match ? this.translate.instant(`contracts.types.${match.translationKey}`) : name;
  }

  protected contractStatusLabel(name: string): string {
    const match = CONTRACT_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`contracts.statuses.${match.translationKey}`) : name;
  }

  protected adjustmentTypeLabel(name: string): string {
    const match = ADJUSTMENT_TYPES.find((t) => t.name === name);
    return match ? this.translate.instant(`attendanceAdjustments.types.${match.translationKey}`) : name;
  }

  protected correctionStatusLabel(name: string): string {
    const match = CORRECTION_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`attendanceAdjustments.statuses.${match.translationKey}`) : name;
  }

  protected rosterPeriodStatusLabel(status: string): string {
    if (!ROSTER_PERIOD_STATUSES.includes(status)) {
      return status;
    }
    const key = status.charAt(0).toLowerCase() + status.slice(1);
    return this.translate.instant(`ess.roster.periodStatuses.${key}`);
  }

  protected shiftSwapTypeLabel(name: string): string {
    const match = SHIFT_SWAP_TYPES.find((t) => t.name === name);
    return match ? this.translate.instant(`shiftMarketplace.types.${match.translationKey}`) : name;
  }

  protected shiftSwapStatusLabel(name: string): string {
    const match = SHIFT_SWAP_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`shiftMarketplace.statuses.${match.translationKey}`) : name;
  }

  protected leaveRequestStatusLabel(name: string): string {
    const match = LEAVE_REQUEST_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`leaveRequests.statuses.${match.translationKey}`) : name;
  }

  protected overtimeTypeLabel(label: string): string {
    const match = OVERTIME_TYPES.find((t) => t.label === label);
    return match ? this.translate.instant(`overtime.types.${match.translationKey}`) : label;
  }

  protected overtimeStatusLabel(name: string): string {
    const match = OVERTIME_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`overtime.statuses.${match.translationKey}`) : name;
  }

  protected resignationStatusLabel(name: string): string {
    const match = RESIGNATION_REQUEST_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`resignationRequests.statuses.${match.translationKey}`) : name;
  }

  protected payslipStatusLabel(name: string): string {
    const match = PAYSLIP_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`payslips.statuses.${match.translationKey}`) : name;
  }

  protected benefitStatusLabel(name: string): string {
    const match = BENEFIT_ENROLLMENT_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`benefits.enrollmentStatuses.${match.translationKey}`) : name;
  }

  protected dependentRelationshipLabel(name: string): string {
    const match = DEPENDENT_RELATIONSHIPS.find((r) => r.name === name);
    return match ? this.translate.instant(`employeeDependents.relationshipTypes.${match.translationKey}`) : name;
  }

  protected loanTypeLabel(name: string): string {
    const match = LOAN_TYPES.find((t) => t.name === name);
    return match ? this.translate.instant(`loans.types.${match.translationKey}`) : name;
  }

  protected loanStatusLabel(name: string): string {
    const match = LOAN_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`loans.statuses.${match.translationKey}`) : name;
  }

  protected expenseClaimStatusLabel(name: string): string {
    const match = EXPENSE_CLAIM_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`expenseClaims.statuses.${match.translationKey}`) : name;
  }

  protected trainingStatusLabel(name: string): string {
    const match = TRAINING_ENROLLMENT_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`training.sessions.enrollmentStatuses.${match.translationKey}`) : name;
  }

  protected credentialCategoryLabel(name: string): string {
    const match = CREDENTIAL_CATEGORIES.find((c) => c.name === name);
    return match ? this.translate.instant(`privileges.credentialCategories.${match.translationKey}`) : name;
  }

  protected credentialStatusLabel(name: string): string {
    const match = CREDENTIAL_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`credentials.verificationStatuses.${match.translationKey}`) : name;
  }

  protected goalStatusLabel(name: string): string {
    const match = GOAL_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`goals.statuses.${match.translationKey}`) : name;
  }

  protected performanceReviewTypeLabel(name: string): string {
    const match = PERFORMANCE_REVIEW_TYPES.find((t) => t.name === name);
    return match ? this.translate.instant(`performanceReviews.types.${match.translationKey}`) : name;
  }

  protected performanceReviewStatusLabel(name: string): string {
    const match = PERFORMANCE_REVIEW_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`performanceReviews.statuses.${match.translationKey}`) : name;
  }

  protected submitSelfAssessment(reviewId: string): void {
    this.submittingSelfAssessment.set(true);

    this.essService
      .submitMyPerformanceReviewSelfAssessment(reviewId, {
        selfGoalsScore: this.selfGoalsScore,
        selfCompetenciesScore: this.selfCompetenciesScore,
        selfBehaviorScore: this.selfBehaviorScore,
        selfAttendanceScore: this.selfAttendanceScore,
        selfComments: this.selfAssessmentComments || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('ess.performance.toast.selfAssessmentSubmitted'));
          this.selfAssessmentComments = '';
          this.submittingSelfAssessment.set(false);
          this.essService.listMyPerformanceReviews(null, null, 1, 50).subscribe((page) => this.performanceReviews.set([...page.items]));
        },
        error: () => {
          this.toastService.error(this.translate.instant('ess.performance.toast.selfAssessmentFailed'));
          this.submittingSelfAssessment.set(false);
        },
      });
  }

  protected letterTypeLabel(name: string): string {
    const match = LETTER_TYPES.find((t) => t.name === name);
    return match ? this.translate.instant(`letters.types.${match.translationKey}`) : name;
  }

  protected surveyTypeLabel(name: string): string {
    const match = SURVEY_TYPES.find((t) => t.name === name);
    return match ? this.translate.instant(`surveys.types.${match.translationKey}`) : name;
  }

  protected ticketCategoryLabel(name: string): string {
    return this.translate.instant(`hrTickets.categories.${ticketCategoryTranslationKey(name)}`);
  }

  protected ticketPriorityLabel(name: string): string {
    return this.translate.instant(`hrTickets.priorities.${ticketPriorityTranslationKey(name)}`);
  }

  protected ticketStatusLabel(name: string): string {
    return this.translate.instant(`hrTickets.statuses.${ticketStatusTranslationKey(name)}`);
  }

  protected employmentStatusLabel(name: string): string {
    const match = EMPLOYMENT_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`employees.types.employmentStatuses.${match.translationKey}`) : name;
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
        const today = localDateKey();
        const monthAgo = localDateKey(new Date(Date.now() - 30 * 24 * 60 * 60 * 1000));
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
      case 'resignation':
        this.essService.listMyResignationRequests().subscribe((requests) => this.resignationRequests.set([...requests]));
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

        this.toastService.error(this.translate.instant('ess.profile.toast.loadFailed'));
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
          this.toastService.success(this.translate.instant('ess.profile.toast.contactUpdated'));
          this.savingContact.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('ess.profile.toast.contactUpdateFailed'));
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
      this.toastService.error(this.translate.instant('ess.attendance.toast.checkInOrOutRequired'));
      return;
    }

    this.submittingCorrection.set(true);

    // The employee picks clock times on the attendance date, in their own zone; the API stores
    // instants. A check-out earlier than the check-in is a night shift ending the next morning.
    const checkIn = this.correctionCheckIn ? new Date(`${this.correctionDate}T${this.correctionCheckIn}`) : null;
    const checkOut = this.correctionCheckOut ? new Date(`${this.correctionDate}T${this.correctionCheckOut}`) : null;
    if (checkIn && checkOut && checkOut <= checkIn) {
      checkOut.setDate(checkOut.getDate() + 1);
    }

    this.essService
      .submitAttendanceCorrection({
        attendanceDate: this.correctionDate,
        adjustmentType: this.correctionType,
        requestedCheckInAt: checkIn?.toISOString() ?? null,
        requestedCheckOutAt: checkOut?.toISOString() ?? null,
        reason: this.correctionReason,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('ess.attendance.toast.correctionSubmitted'));
          this.correctionDate = '';
          this.correctionCheckIn = '';
          this.correctionCheckOut = '';
          this.correctionReason = '';
          this.submittingCorrection.set(false);
          this.loadCorrections();
        },
        error: () => {
          this.toastService.error(this.translate.instant('ess.attendance.toast.correctionSubmitFailed'));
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
        this.toastService.success(this.translate.instant('ess.roster.toast.shiftClaimed'));
        this.claimingId.set(null);
        this.onPeriodChange(this.selectedPeriodId());
      },
      error: () => {
        this.toastService.error(this.translate.instant('ess.roster.toast.claimFailed'));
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
          this.toastService.success(this.translate.instant('ess.roster.toast.swapSubmitted'));
          this.swapRequesterEntryId = null;
          this.swapTargetEmployeeId = null;
          this.swapTargetEntryId = '';
          this.swapReason = '';
          this.submittingSwap.set(false);
          this.loadShiftSwapRequests();
        },
        error: () => {
          this.toastService.error(this.translate.instant('ess.roster.toast.swapSubmitFailed'));
          this.submittingSwap.set(false);
        },
      });
  }

  protected cancelSwap(request: ShiftSwapRequest): void {
    this.essService.cancelMyShiftSwapRequest(request.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('ess.roster.toast.swapCancelled'));
        this.loadShiftSwapRequests();
      },
      error: () => this.toastService.error(this.translate.instant('ess.roster.toast.swapCancelFailed')),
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
          this.toastService.success(this.translate.instant('ess.leave.toast.submitted'));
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
          this.toastService.error(this.translate.instant('ess.leave.toast.submitFailed'));
          this.submittingLeave.set(false);
        },
      });
  }

  protected cancelLeaveRequest(request: LeaveRequest): void {
    this.essService.cancelLeaveRequest(request.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('ess.leave.toast.cancelled'));
        this.loadLeaveRequests();
      },
      error: () => this.toastService.error(this.translate.instant('ess.leave.toast.cancelFailed')),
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
          this.toastService.success(this.translate.instant('ess.overtime.toast.submitted'));
          this.overtimeDate = '';
          this.overtimeHours = 0;
          this.overtimeReason = '';
          this.submittingOvertime.set(false);
          this.essService.listMyOvertimeRequests(null).subscribe((requests) => this.overtimeRequests.set([...requests]));
        },
        error: () => {
          this.toastService.error(this.translate.instant('ess.overtime.toast.submitFailed'));
          this.submittingOvertime.set(false);
        },
      });
  }

  // ---- Resignation ----

  protected createResignation(): void {
    if (!this.resignationLastWorkingDate) {
      return;
    }

    this.submittingResignation.set(true);

    this.essService
      .submitResignationRequest({
        requestedLastWorkingDate: this.resignationLastWorkingDate,
        reason: this.resignationReason || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('ess.resignation.toast.submitted'));
          this.resignationLastWorkingDate = '';
          this.resignationReason = '';
          this.submittingResignation.set(false);
          this.essService.listMyResignationRequests().subscribe((requests) => this.resignationRequests.set([...requests]));
        },
        error: () => {
          this.toastService.error(this.translate.instant('ess.resignation.toast.submitFailed'));
          this.submittingResignation.set(false);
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
        this.toastService.success(this.translate.instant('ess.expenses.toast.claimCreated'));
        this.expenseCostCenterId = null;
        this.submittingExpenseClaim.set(false);
        this.loadExpenseClaims();
      },
      error: () => {
        this.toastService.error(this.translate.instant('ess.expenses.toast.claimCreateFailed'));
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
          this.toastService.success(this.translate.instant('ess.expenses.toast.lineAdded'));
          this.expenseLineAmount = 0;
          this.expenseLineDescription = '';
          this.addingExpenseLine.set(false);
          this.loadExpenseClaims();
        },
        error: () => {
          this.toastService.error(this.translate.instant('ess.expenses.toast.lineAddFailed'));
          this.addingExpenseLine.set(false);
        },
      });
  }

  protected submitExpenseClaim(claim: ExpenseClaim): void {
    this.essService.submitExpenseClaim(claim.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('ess.expenses.toast.claimSubmitted'));
        this.loadExpenseClaims();
      },
      error: () => this.toastService.error(this.translate.instant('ess.expenses.toast.claimSubmitFailed')),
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

  /** Fetches the survey's full question list for the response form via the ESS-scoped endpoint
   * (gated on hr:ess:access, not the admin hr:surveys:read), so any employee can actually respond. */
  protected selectSurvey(survey: Survey): void {
    this.selectedSurvey.set(null);
    this.surveyDetailUnavailable.set(false);
    this.surveyAnswerValues = {};
    this.loadingSurveyDetail.set(true);

    this.essService.getSurveyById(survey.id).subscribe({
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
        this.toastService.success(this.translate.instant('ess.surveys.toast.responseSubmitted'));
        this.selectedSurvey.set(null);
        this.surveyAnswerValues = {};
        this.submittingSurveyResponse.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('ess.surveys.toast.responseSubmitFailed'));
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
          this.toastService.success(this.translate.instant('ess.tickets.toast.submitted'));
          this.ticketSubject = '';
          this.ticketDescription = '';
          this.submittingTicket.set(false);
          this.loadTickets();
          this.essService.getMyTicketById(id).subscribe((t) => this.selectedTicket.set(t));
        },
        error: () => {
          this.toastService.error(this.translate.instant('ess.tickets.toast.submitFailed'));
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
        this.toastService.success(this.translate.instant('ess.tickets.toast.commentAdded'));
        this.newTicketCommentInput = '';
        this.addingTicketComment.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('ess.tickets.toast.commentAddFailed'));
        this.addingTicketComment.set(false);
      },
    });
  }
}
