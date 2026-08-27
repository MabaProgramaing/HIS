import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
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

const TABS: { id: MssTab; label: string }[] = [
  { id: 'profile', label: 'Team Profile' },
  { id: 'attendance', label: 'Team Attendance' },
  { id: 'roster', label: 'Team Roster' },
  { id: 'approvals', label: 'Approvals' },
  { id: 'documents', label: 'Team Documents' },
  { id: 'probation', label: 'Team Probation' },
  { id: 'performance', label: 'Team Performance' },
  { id: 'goals', label: 'Team Goals' },
  { id: 'training', label: 'Training Compliance' },
  { id: 'credentials', label: 'Credential Expiry' },
  { id: 'workforce', label: 'Headcount & Cost' },
  { id: 'requisitions', label: 'Open Requisitions' },
  { id: 'salary-reviews', label: 'Salary Reviews' },
];

const REQUISITION_STATUS_OPTIONS = REQUISITION_STATUSES.map((label, index) => ({ value: index + 1, label }));

@Component({
  selector: 'his-hr-mss-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Manager Self-Service</h1>

        @if (notLinked()) {
          <p class="master-data-page__empty">
            Your account is not yet linked to an employee record, so manager self-service isn't available.
            Contact HR to get your account linked.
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

        <!-- Team Profile -->
        @if (activeTab() === 'profile') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">My Team</h2>
            @if (teamProfile().length === 0) {
              <p class="master-data-page__empty">No direct reports found.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>Number</th><th>Name</th><th>Position</th><th>Status</th></tr></thead>
                  <tbody>
                    @for (e of teamProfile(); track e.id) {
                      <tr><td class="master-data-page__code">{{ e.employeeNumber }}</td><td>{{ e.fullName }}</td><td>{{ e.currentPositionCode }} — {{ e.currentJobName }}</td><td>{{ e.employmentStatus }}</td></tr>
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
            <h2 class="master-data-page__card-title">Team Attendance</h2>
            <div class="eval-page__row">
              <gl-input type="date" label="From" [(ngModel)]="attDateFrom" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
              <gl-input type="date" label="To" [(ngModel)]="attDateTo" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
            </div>
            <label class="master-data-page__toggle">
              <input type="checkbox" [(ngModel)]="attExceptionsOnly" [ngModelOptions]="{ standalone: true }" />
              Exceptions only
            </label>
            <div class="master-data-page__form-actions">
              <gl-button [disabled]="!attDateFrom || !attDateTo" (pressed)="loadTeamAttendance()">Load</gl-button>
            </div>
            @if (teamAttendance().length === 0) {
              <p class="master-data-page__empty">No attendance records for this range.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>Employee</th><th>Date</th><th>Check In</th><th>Check Out</th><th>Late (min)</th></tr></thead>
                  <tbody>
                    @for (a of teamAttendance(); track a.id) {
                      <tr><td>{{ a.employeeName }}</td><td>{{ a.attendanceDate }}</td><td>{{ a.checkInAt ?? '—' }}</td><td>{{ a.checkOutAt ?? '—' }}</td><td>{{ a.lateMinutes }}</td></tr>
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
            <h2 class="master-data-page__card-title">Team Roster</h2>
            <label class="master-data-page__field">
              Period
              <select class="master-data-page__select" [ngModel]="selectedPeriodId()" (ngModelChange)="onPeriodChange($event)">
                <option [ngValue]="null">Select period...</option>
                @for (p of rosterPeriods(); track p.id) { <option [ngValue]="p.id">{{ p.periodStart }} → {{ p.periodEnd }} ({{ p.status }})</option> }
              </select>
            </label>
            @if (rosterEntries().length === 0) {
              <p class="master-data-page__empty">No entries in this period.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>Employee</th><th>Date</th><th>Shift</th></tr></thead>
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
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Pending Leave</h2>
              <gl-input label="Rejection Reason (required to reject)" [(ngModel)]="leaveRejectReasonInput" [ngModelOptions]="{ standalone: true }" />
              @if (pendingLeave().length === 0) {
                <p class="master-data-page__empty">Nothing pending.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Employee</th><th>Type</th><th>Dates</th><th></th></tr></thead>
                    <tbody>
                      @for (r of pendingLeave(); track r.id) {
                        <tr>
                          <td>{{ r.employeeName }}</td><td>{{ r.leaveTypeName }}</td><td>{{ r.startDate }} → {{ r.endDate }}</td>
                          <td>
                            <gl-button variant="ghost" (pressed)="approveLeave(r)">Approve</gl-button>
                            <gl-button variant="ghost" [disabled]="!leaveRejectReasonInput" (pressed)="rejectLeave(r)">Reject</gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }

              <h2 class="master-data-page__card-title">Pending Overtime</h2>
              @if (pendingOvertime().length === 0) {
                <p class="master-data-page__empty">Nothing pending.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Employee</th><th>Date</th><th>Hours</th><th></th></tr></thead>
                    <tbody>
                      @for (o of pendingOvertime(); track o.id) {
                        <tr>
                          <td>{{ o.employeeName }}</td><td>{{ o.overtimeDate }}</td><td>{{ o.requestedHours }}</td>
                          <td>
                            <gl-button variant="ghost" (pressed)="approveOvertime(o)">Approve</gl-button>
                            <gl-button variant="ghost" (pressed)="rejectOvertime(o)">Reject</gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Pending Attendance Corrections</h2>
              @if (pendingCorrections().length === 0) {
                <p class="master-data-page__empty">Nothing pending.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Employee</th><th>Date</th><th>Type</th><th></th></tr></thead>
                    <tbody>
                      @for (c of pendingCorrections(); track c.id) {
                        <tr>
                          <td>{{ c.employeeName }}</td><td>{{ c.attendanceDate }}</td><td>{{ c.adjustmentType }}</td>
                          <td>
                            <gl-button variant="ghost" (pressed)="approveCorrection(c)">Approve</gl-button>
                            <gl-button variant="ghost" (pressed)="rejectCorrection(c)">Reject</gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }

              <h2 class="master-data-page__card-title">Pending Shift Swaps</h2>
              @if (pendingSwaps().length === 0) {
                <p class="master-data-page__empty">Nothing pending.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead><tr><th>Requester</th><th>Target</th><th></th></tr></thead>
                    <tbody>
                      @for (s of pendingSwaps(); track s.id) {
                        <tr>
                          <td>{{ s.requesterEmployeeName }}</td><td>{{ s.targetEmployeeName }}</td>
                          <td>
                            <gl-button variant="ghost" (pressed)="approveSwap(s)">Approve</gl-button>
                            <gl-button variant="ghost" (pressed)="rejectSwap(s)">Reject</gl-button>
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
            <h2 class="master-data-page__card-title">Team Documents</h2>
            @if (teamDocuments().length === 0) {
              <p class="master-data-page__empty">No documents visible for your team.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>Employee</th><th>Type</th><th>Expiry</th><th>Verification</th></tr></thead>
                  <tbody>
                    @for (d of teamDocuments(); track d.id) {
                      <tr><td>{{ d.employeeName }}</td><td>{{ d.documentType }}</td><td>{{ d.expiryDate ?? '—' }}</td><td>{{ d.verificationStatus }}</td></tr>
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
            <h2 class="master-data-page__card-title">Team Probation</h2>
            @if (teamProbation().length === 0) {
              <p class="master-data-page__empty">No probation records for your team.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>Employee</th><th>Start</th><th>Ends</th><th>Status</th></tr></thead>
                  <tbody>
                    @for (p of teamProbation(); track p.id) {
                      <tr><td>{{ p.employeeName }}</td><td>{{ p.startDate }}</td><td>{{ p.currentEndDate }}</td><td>{{ p.status }}</td></tr>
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
            <h2 class="master-data-page__card-title">Team Performance Reviews</h2>
            @if (teamPerformanceReviews().length === 0) {
              <p class="master-data-page__empty">No performance reviews for your team.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>Employee</th><th>Cycle</th><th>Overall Score</th><th>Status</th></tr></thead>
                  <tbody>
                    @for (r of teamPerformanceReviews(); track r.id) {
                      <tr><td>{{ r.employeeName }}</td><td>{{ r.cycleName }}</td><td>{{ r.overallScore ?? '—' }}</td><td>{{ r.status }}</td></tr>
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
            <h2 class="master-data-page__card-title">Team Goals</h2>
            @if (teamGoals().length === 0) {
              <p class="master-data-page__empty">No goals for your team.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>Employee</th><th>Description</th><th>Due</th><th>Progress</th><th>Status</th></tr></thead>
                  <tbody>
                    @for (g of teamGoals(); track g.id) {
                      <tr><td>{{ g.employeeName }}</td><td>{{ g.description }}</td><td>{{ g.dueDate }}</td><td>{{ g.progressPercent }}%</td><td>{{ g.status }}</td></tr>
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
            <h2 class="master-data-page__card-title">Team Training Compliance</h2>
            @if (trainingCompliance().length === 0) {
              <p class="master-data-page__empty">No compliance data for your team.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>Employee</th><th>Courses</th></tr></thead>
                  <tbody>
                    @for (row of trainingCompliance(); track row.employeeId) {
                      <tr>
                        <td>{{ row.employeeName }}</td>
                        <td>
                          @for (c of row.courses; track c.courseId) {
                            <span>{{ c.courseName }}: {{ c.status }}@if (!$last) { , }</span>
                          }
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
            <h2 class="master-data-page__card-title">Team Credential Expiry</h2>
            <gl-input label="Days Ahead" type="number" [(ngModel)]="credentialDaysAhead" [ngModelOptions]="{ standalone: true }" />
            <div class="master-data-page__form-actions">
              <gl-button (pressed)="loadCredentialExpiry()">Refresh</gl-button>
            </div>
            @if (credentialExpiry().length === 0) {
              <p class="master-data-page__empty">No credentials expiring in this window.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>Employee</th><th>Category</th><th>Expiry</th><th>Status</th></tr></thead>
                  <tbody>
                    @for (c of credentialExpiry(); track c.id) {
                      <tr><td>{{ c.employeeName }}</td><td>{{ c.category }}</td><td>{{ c.expiryDate }}</td><td>{{ c.status }}</td></tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }

        <!-- Headcount & Cost -->
        @if (activeTab() === 'workforce') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card" style="grid-column: 1 / -1;">
              <div class="eval-page__row">
                <gl-input type="date" label="Period Start" [(ngModel)]="workforcePeriodStart" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                <gl-input type="date" label="Period End" [(ngModel)]="workforcePeriodEnd" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
              </div>
              <div class="master-data-page__form-actions">
                <gl-button [disabled]="!workforcePeriodStart || !workforcePeriodEnd" (pressed)="loadWorkforce()">Load</gl-button>
              </div>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Headcount</h2>
              @if (headcount(); as h) {
                @if (h.rows.length === 0) {
                  <p class="master-data-page__empty">No rows for this period.</p>
                } @else {
                  <div class="master-data-page__table-wrap">
                    <table class="master-data-page__table">
                      <thead><tr><th>Org Unit</th><th>Headcount</th><th>Vacancies</th></tr></thead>
                      <tbody>
                        @for (r of h.rows; track r.orgUnitId) {
                          <tr><td>{{ r.orgUnitName }}</td><td>{{ r.currentHeadcount }}</td><td>{{ r.vacancies }}</td></tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
              } @else {
                <p class="master-data-page__empty">Load a period to see headcount.</p>
              }
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Workforce Cost</h2>
              @if (workforceCost(); as w) {
                @if (w.rows.length === 0) {
                  <p class="master-data-page__empty">No rows for this period.</p>
                } @else {
                  <div class="master-data-page__table-wrap">
                    <table class="master-data-page__table">
                      <thead><tr><th>Org Unit</th><th>Salary Cost</th><th>Total Cost</th></tr></thead>
                      <tbody>
                        @for (r of w.rows; track r.orgUnitId) {
                          <tr><td>{{ r.orgUnitName }}</td><td>{{ r.salaryCost }}</td><td>{{ r.totalCost }}</td></tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
              } @else {
                <p class="master-data-page__empty">Load a period to see workforce cost.</p>
              }
            </section>
          </div>
        }

        <!-- Open Requisitions -->
        @if (activeTab() === 'requisitions') {
          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">Open Requisitions</h2>
              <label class="master-data-page__field">
                Status
                <select class="master-data-page__select" [ngModel]="requisitionStatusFilter()" (ngModelChange)="onRequisitionStatusChange($event)">
                  <option [ngValue]="null">All statuses</option>
                  @for (s of requisitionStatuses; track s.value) { <option [ngValue]="s.value">{{ s.label }}</option> }
                </select>
              </label>
            </div>
            @if (requisitions().length === 0) {
              <p class="master-data-page__empty">No requisitions found.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>Number</th><th>Position</th><th>Vacancies</th><th>Filled</th><th>Status</th></tr></thead>
                  <tbody>
                    @for (r of requisitions(); track r.id) {
                      <tr><td class="master-data-page__code">{{ r.requisitionNumber }}</td><td>{{ r.positionCode }} — {{ r.jobName }}</td><td>{{ r.vacancyCount }}</td><td>{{ r.filledCount }}</td><td>{{ r.status }}</td></tr>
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
            <h2 class="master-data-page__card-title">Pending Salary Reviews</h2>
            @if (salaryReviews().length === 0) {
              <p class="master-data-page__empty">No pending salary reviews.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead><tr><th>Employee</th><th>Change Type</th><th>Current</th><th>Proposed</th><th>Status</th></tr></thead>
                  <tbody>
                    @for (r of salaryReviews(); track r.id) {
                      <tr><td>{{ r.employeeName }}</td><td>{{ r.changeType }}</td><td>{{ r.currentSalary }}</td><td>{{ r.proposedSalary }}</td><td>{{ r.status }}</td></tr>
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
  styleUrl: '../privileges/privileges.page.scss',
})
export class MssPage {
  private readonly mssService = inject(MssService);
  private readonly toastService = inject(ToastService);

  protected readonly tabs = TABS;
  protected readonly activeTab = signal<MssTab>('profile');
  private readonly loadedTabs = new Set<MssTab>();

  protected readonly requisitionStatuses = REQUISITION_STATUS_OPTIONS;

  // Team Profile
  protected readonly teamProfile = signal<Employee[]>([]);
  protected readonly notLinked = signal(false);

  // Team Attendance
  protected readonly teamAttendance = signal<AttendanceRecord[]>([]);
  protected attDateFrom = '';
  protected attDateTo = '';
  protected attExceptionsOnly = false;

  // Team Roster
  protected readonly rosterPeriods = signal<RosterPeriod[]>([]);
  protected readonly selectedPeriodId = signal<string | null>(null);
  protected readonly rosterEntries = signal<RosterEntry[]>([]);

  // Approvals
  protected leaveRejectReasonInput = '';
  protected readonly pendingLeave = signal<LeaveRequest[]>([]);
  protected readonly pendingOvertime = signal<OvertimeRequest[]>([]);
  protected readonly pendingCorrections = signal<AttendanceAdjustmentRequest[]>([]);
  protected readonly pendingSwaps = signal<ShiftSwapRequest[]>([]);

  // Team Documents / Probation / Performance / Goals
  protected readonly teamDocuments = signal<EmployeeDocument[]>([]);
  protected readonly teamProbation = signal<ProbationRecordSummary[]>([]);
  protected readonly teamPerformanceReviews = signal<PerformanceReview[]>([]);
  protected readonly teamGoals = signal<PerformanceGoal[]>([]);

  // Training Compliance / Credential Expiry
  protected readonly trainingCompliance = signal<TrainingComplianceRow[]>([]);
  protected readonly credentialExpiry = signal<Credential[]>([]);
  protected credentialDaysAhead = 90;

  // Headcount & Workforce Cost
  protected readonly headcount = signal<WorkforcePlanningSummary | null>(null);
  protected readonly workforceCost = signal<WorkforceCostingReport | null>(null);
  protected workforcePeriodStart = '';
  protected workforcePeriodEnd = '';

  // Requisitions / Salary Reviews
  protected readonly requisitions = signal<Requisition[]>([]);
  protected readonly requisitionStatusFilter = signal<number | null>(null);
  protected readonly salaryReviews = signal<CompensationChangeRequest[]>([]);

  constructor() {
    this.loadTeamProfile();
  }

  protected setTab(tab: MssTab): void {
    this.activeTab.set(tab);

    if (this.loadedTabs.has(tab)) {
      return;
    }

    this.loadedTabs.add(tab);

    switch (tab) {
      case 'attendance': {
        const today = new Date().toISOString().substring(0, 10);
        const weekAgo = new Date(Date.now() - 7 * 24 * 60 * 60 * 1000).toISOString().substring(0, 10);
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

        this.toastService.error('Failed to load your team.');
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
        this.toastService.success('Leave request approved.');
        this.loadApprovals();
      },
      error: () => this.toastService.error('Failed to approve leave request.'),
    });
  }

  protected rejectLeave(r: LeaveRequest): void {
    if (!this.leaveRejectReasonInput) {
      return;
    }

    this.mssService.rejectLeaveRequest(r.id, this.leaveRejectReasonInput).subscribe({
      next: () => {
        this.toastService.success('Leave request rejected.');
        this.leaveRejectReasonInput = '';
        this.loadApprovals();
      },
      error: () => this.toastService.error('Failed to reject leave request.'),
    });
  }

  protected approveOvertime(o: OvertimeRequest): void {
    this.mssService.approveOvertimeRequest(o.id, null).subscribe({
      next: () => {
        this.toastService.success('Overtime request approved.');
        this.loadApprovals();
      },
      error: () => this.toastService.error('Failed to approve overtime request.'),
    });
  }

  protected rejectOvertime(o: OvertimeRequest): void {
    this.mssService.rejectOvertimeRequest(o.id, null).subscribe({
      next: () => {
        this.toastService.success('Overtime request rejected.');
        this.loadApprovals();
      },
      error: () => this.toastService.error('Failed to reject overtime request.'),
    });
  }

  protected approveCorrection(c: AttendanceAdjustmentRequest): void {
    this.mssService.approveAttendanceCorrection(c.id, null).subscribe({
      next: () => {
        this.toastService.success('Correction approved.');
        this.loadApprovals();
      },
      error: () => this.toastService.error('Failed to approve correction.'),
    });
  }

  protected rejectCorrection(c: AttendanceAdjustmentRequest): void {
    this.mssService.rejectAttendanceCorrection(c.id, null).subscribe({
      next: () => {
        this.toastService.success('Correction rejected.');
        this.loadApprovals();
      },
      error: () => this.toastService.error('Failed to reject correction.'),
    });
  }

  protected approveSwap(s: ShiftSwapRequest): void {
    this.mssService.approveShiftSwapRequest(s.id, null).subscribe({
      next: () => {
        this.toastService.success('Shift swap approved.');
        this.loadApprovals();
      },
      error: () => this.toastService.error('Failed to approve shift swap.'),
    });
  }

  protected rejectSwap(s: ShiftSwapRequest): void {
    this.mssService.rejectShiftSwapRequest(s.id, null).subscribe({
      next: () => {
        this.toastService.success('Shift swap rejected.');
        this.loadApprovals();
      },
      error: () => this.toastService.error('Failed to reject shift swap.'),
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
}
