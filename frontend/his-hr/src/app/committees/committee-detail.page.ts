import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  InputComponent,
  SkeletonComponent,
  statusBadgeTone,
  ToastService,
  type AppError,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { COMMITTEE_MEETING_STATUSES, COMMITTEE_MEMBER_ROLES, CommitteeDetail, CommitteeMeeting } from './committee.models';
import { CommitteeService } from './committee.service';

@Component({
  selector: 'his-hr-committee-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (detail(); as d) {
        <div class="contract-form">
          <h1>{{ d.committee.name }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}: <strong>{{ (d.committee.isActive ? 'common.active' : 'common.inactive') | translate }}</strong>
              @if (d.committee.description) { &middot; {{ d.committee.description }} }
            </span>
            <div class="contract-form__status-actions">
              @if (d.committee.isActive) {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="deactivateCommittee()">{{ 'committees.detail.deactivateCommittee' | translate }}</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'committees.detail.membersTitle' | translate }}</div>

            @if (d.members.length === 0) {
              <p class="privilege-detail__empty">{{ 'committees.detail.noMembers' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'committees.detail.employee' | translate }}</th>
                      <th>{{ 'committees.detail.role' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (member of d.members; track member.id) {
                      <tr>
                        <td>{{ member.employeeName }}</td>
                        <td>{{ memberRoleLabel(member.role) }}</td>
                        <td>{{ (member.isActive ? 'common.active' : 'common.inactive') | translate }}</td>
                        <td class="master-data-page__actions-col">
                          @if (member.isActive) {
                            <gl-button variant="ghost" (pressed)="deactivateMember(member.id)">{{ 'common.deactivate' | translate }}</gl-button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }

            <div class="contract-form__section-title">{{ 'committees.detail.addMemberTitle' | translate }}</div>
            <div class="eval-page__row">
              <label class="master-data-page__field">
                {{ 'committees.detail.employee' | translate }} <span aria-hidden="true">*</span>
                <select class="master-data-page__select" [(ngModel)]="newMemberEmployeeIdInput" [ngModelOptions]="{ standalone: true }">
                  <option [ngValue]="null">{{ 'committees.detail.selectEmployee' | translate }}</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }} ({{ e.employeeNumber }})</option>
                  }
                </select>
              </label>
              <label class="master-data-page__field">
                {{ 'committees.detail.role' | translate }}
                <select class="master-data-page__select" [(ngModel)]="newMemberRoleInput" [ngModelOptions]="{ standalone: true }">
                  @for (r of memberRoleOptions(); track r.value) {
                    <option [ngValue]="r.value">{{ r.label }}</option>
                  }
                </select>
              </label>
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="addingMember()" [disabled]="!newMemberEmployeeIdInput" (pressed)="addMember()">{{ 'committees.detail.addMemberButton' | translate }}</gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'committees.detail.meetingsTitle' | translate }}</div>

            @if (meetings().length === 0) {
              <p class="privilege-detail__empty">{{ 'committees.detail.noMeetings' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'committees.detail.scheduledAt' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th>{{ 'committees.detail.quorum' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (m of meetings(); track m.id) {
                      <tr (click)="openMeeting(m)" class="master-data-page__row">
                        <td>{{ m.scheduledAt }}</td>
                        <td><span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(m.status)">{{ meetingStatusLabel(m.status) }}</span></td>
                        <td>
                          {{ m.attendeeCount }} / {{ m.quorumRequired }}
                          @if (m.isQuorumMet) { ({{ 'committees.detail.quorumMet' | translate }}) } @else { ({{ 'committees.detail.quorumNotMet' | translate }}) }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }

            <div class="contract-form__section-title">{{ 'committees.detail.scheduleMeetingTitle' | translate }}</div>
            <div class="eval-page__row">
              <gl-input
                [label]="'committees.detail.scheduledAtUtc' | translate"
                [(ngModel)]="newMeetingScheduledAtInput"
                [ngModelOptions]="{ standalone: true }"
                [placeholder]="'committees.detail.scheduledAtPlaceholder' | translate"
              />
              <gl-input
                [label]="'committees.detail.quorumRequired' | translate"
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
                {{ 'committees.detail.scheduleMeetingButton' | translate }}
              </gl-button>
            </div>
          </section>
        </div>
      } @else {
        <div class="contract-form">
          <div class="contract-form__card">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="contract-form__card">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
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
  private readonly translate = inject(TranslateService);

  protected readonly memberRoleOptions = computed(() => {
    this.translate.currentLang();
    return COMMITTEE_MEMBER_ROLES.map((r) => ({ value: r.value, label: this.translate.instant(`committees.memberRoles.${r.translationKey}`) }));
  });
  protected readonly detail = signal<CommitteeDetail | null>(null);
  protected readonly meetings = signal<CommitteeMeeting[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly addingMember = signal(false);
  protected readonly schedulingMeeting = signal(false);
  protected readonly badgeTone = statusBadgeTone;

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
        this.toastService.success(this.translate.instant('committees.toast.deactivated'));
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
          this.toastService.success(this.translate.instant('committees.toast.memberAdded'));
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
        this.toastService.success(this.translate.instant('committees.toast.memberDeactivated'));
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
          this.toastService.success(this.translate.instant('committees.toast.meetingScheduled'));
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

  protected memberRoleLabel(name: string): string {
    const role = COMMITTEE_MEMBER_ROLES.find((r) => r.name === name);
    return role ? this.translate.instant(`committees.memberRoles.${role.translationKey}`) : name;
  }

  protected meetingStatusLabel(name: string): string {
    const status = COMMITTEE_MEETING_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`committees.meetingStatuses.${status.translationKey}`) : name;
  }
}
