import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService, type AppError } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { COMMITTEE_MEETING_STATUSES, COMMITTEE_MEMBER_ROLES, CommitteeDetail, CommitteeMeeting } from './committee.models';
import { CommitteeService } from './committee.service';

@Component({
  selector: 'his-hr-committee-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (detail(); as d) {
        <div class="contract-form">
          <h1>{{ d.committee.name }}</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ d.committee.isActive ? 'Active' : 'Inactive' }}</strong> @if (d.committee.description) { &middot; {{ d.committee.description }} }</span>
            <div class="contract-form__status-actions">
              @if (d.committee.isActive) {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="deactivateCommittee()">Deactivate Committee</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Members</div>

            @if (d.members.length === 0) {
              <p class="privilege-detail__empty">No members yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Role</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (member of d.members; track member.id) {
                      <tr>
                        <td>{{ member.employeeName }}</td>
                        <td>{{ member.role }}</td>
                        <td>{{ member.isActive ? 'Active' : 'Inactive' }}</td>
                        <td class="master-data-page__actions-col">
                          @if (member.isActive) {
                            <gl-button variant="ghost" (pressed)="deactivateMember(member.id)">Deactivate</gl-button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }

            <div class="contract-form__section-title">Add Member</div>
            <div class="eval-page__row">
              <label class="master-data-page__field">
                Employee <span aria-hidden="true">*</span>
                <select class="master-data-page__select" [(ngModel)]="newMemberEmployeeIdInput" [ngModelOptions]="{ standalone: true }">
                  <option [ngValue]="null">Select employee...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }} ({{ e.employeeNumber }})</option>
                  }
                </select>
              </label>
              <label class="master-data-page__field">
                Role
                <select class="master-data-page__select" [(ngModel)]="newMemberRoleInput" [ngModelOptions]="{ standalone: true }">
                  @for (r of memberRoles; track r.value) {
                    <option [ngValue]="r.value">{{ r.label }}</option>
                  }
                </select>
              </label>
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="addingMember()" [disabled]="!newMemberEmployeeIdInput" (pressed)="addMember()">Add Member</gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Meetings</div>

            @if (meetings().length === 0) {
              <p class="privilege-detail__empty">No meetings scheduled yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Scheduled At</th>
                      <th>Status</th>
                      <th>Quorum</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (m of meetings(); track m.id) {
                      <tr (click)="openMeeting(m)" class="master-data-page__row">
                        <td>{{ m.scheduledAt }}</td>
                        <td>{{ m.status }}</td>
                        <td>{{ m.attendeeCount }} / {{ m.quorumRequired }} @if (m.isQuorumMet) { (met) } @else { (not met) }</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }

            <div class="contract-form__section-title">Schedule Meeting</div>
            <div class="eval-page__row">
              <gl-input
                label="Scheduled At (UTC)"
                [(ngModel)]="newMeetingScheduledAtInput"
                [ngModelOptions]="{ standalone: true }"
                placeholder="YYYY-MM-DDTHH:mm:ssZ"
              />
              <gl-input
                label="Quorum Required"
                type="number"
                [(ngModel)]="newMeetingQuorumInput"
                [ngModelOptions]="{ standalone: true }"
              />
            </div>
            <div class="master-data-page__form-actions">
              <gl-button
                [loading]="schedulingMeeting()"
                [disabled]="!newMeetingScheduledAtInput || newMeetingQuorumInput < 1"
                (pressed)="scheduleMeeting()"
              >
                Schedule Meeting
              </gl-button>
            </div>
          </section>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class CommitteeDetailPage {
  private readonly committeeService = inject(CommitteeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly memberRoles = COMMITTEE_MEMBER_ROLES;
  protected readonly meetingStatuses = COMMITTEE_MEETING_STATUSES;
  protected readonly detail = signal<CommitteeDetail | null>(null);
  protected readonly meetings = signal<CommitteeMeeting[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly addingMember = signal(false);
  protected readonly schedulingMeeting = signal(false);

  protected newMemberEmployeeIdInput: string | null = null;
  protected newMemberRoleInput = 2;
  protected newMeetingScheduledAtInput = '';
  protected newMeetingQuorumInput = 1;

  private committeeId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.committeeId = id;
        this.load();
      }
    });
  }

  private load(): void {
    this.committeeService.getById(this.committeeId).subscribe({
      next: (detail) => this.detail.set(detail),
      error: (error: AppError) => this.toastService.error(error.detail),
    });

    this.committeeService.listMeetings(this.committeeId, null, 1, 100).subscribe({
      next: (page) => this.meetings.set([...page.items]),
      error: (error: AppError) => this.toastService.error(error.detail),
    });
  }

  protected deactivateCommittee(): void {
    this.actionLoading.set(true);

    this.committeeService.deactivate(this.committeeId).subscribe({
      next: () => {
        this.toastService.success('Committee deactivated.');
        this.actionLoading.set(false);
        this.load();
      },
      error: (error: AppError) => {
        this.toastService.error(error.detail);
        this.actionLoading.set(false);
      },
    });
  }

  protected addMember(): void {
    if (!this.newMemberEmployeeIdInput) {
      return;
    }

    this.addingMember.set(true);

    this.committeeService
      .addMember(
        { committeeId: this.committeeId, employeeId: this.newMemberEmployeeIdInput, role: this.newMemberRoleInput },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Member added.');
          this.addingMember.set(false);
          this.newMemberEmployeeIdInput = null;
          this.newMemberRoleInput = 2;
          this.load();
        },
        error: (error: AppError) => {
          this.toastService.error(error.detail);
          this.addingMember.set(false);
        },
      });
  }

  protected deactivateMember(memberId: string): void {
    this.committeeService.deactivateMember(memberId).subscribe({
      next: () => {
        this.toastService.success('Member deactivated.');
        this.load();
      },
      error: (error: AppError) => this.toastService.error(error.detail),
    });
  }

  protected scheduleMeeting(): void {
    if (!this.newMeetingScheduledAtInput || this.newMeetingQuorumInput < 1) {
      return;
    }

    this.schedulingMeeting.set(true);

    this.committeeService
      .scheduleMeeting(
        { committeeId: this.committeeId, scheduledAt: this.newMeetingScheduledAtInput, quorumRequired: this.newMeetingQuorumInput },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success('Meeting scheduled.');
          this.schedulingMeeting.set(false);
          this.newMeetingScheduledAtInput = '';
          this.newMeetingQuorumInput = 1;
          this.load();
          this.router.navigate(['/committees/meetings', result.id]);
        },
        error: (error: AppError) => {
          this.toastService.error(error.detail);
          this.schedulingMeeting.set(false);
        },
      });
  }

  protected openMeeting(meeting: CommitteeMeeting): void {
    this.router.navigate(['/committees/meetings', meeting.id]);
  }
}
