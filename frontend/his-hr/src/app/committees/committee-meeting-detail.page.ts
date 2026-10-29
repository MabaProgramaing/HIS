import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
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
import {
  COMMITTEE_DECISION_OUTCOMES,
  COMMITTEE_MEETING_STATUSES,
  COMMITTEE_MEMBER_ROLES,
  CommitteeDecision,
  CommitteeMeetingDetail,
  CommitteeMember,
} from './committee.models';
import { CommitteeService } from './committee.service';

@Component({
  selector: 'his-hr-committee-meeting-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (detail(); as d) {
        <div class="contract-form">
          <h1>{{ d.meeting.committeeName }} — {{ d.meeting.scheduledAt }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(d.meeting.status)">{{ meetingStatusLabel(d.meeting.status) }}</span>
              &middot;
              {{ 'committees.meetingDetail.attendance' | translate }}:
              <strong>{{ d.meeting.attendeeCount }} {{ 'committees.meetingDetail.of' | translate }} {{ d.meeting.quorumRequired }}</strong>
              {{ 'committees.meetingDetail.required' | translate }} —
              <strong [style.color]="d.meeting.isQuorumMet ? 'var(--gl-color-success)' : 'var(--gl-color-danger)'">
                {{ (d.meeting.isQuorumMet ? 'committees.meetingDetail.quorumMetFull' : 'committees.meetingDetail.quorumNotMetFull') | translate }}
              </strong>
            </span>
            <div class="contract-form__status-actions">
              @if (d.meeting.status === 'Scheduled') {
                <gl-button [loading]="actionLoading()" (pressed)="hold()">{{ 'committees.meetingDetail.markHeld' | translate }}</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="cancel()">{{ 'committees.meetingDetail.cancelMeeting' | translate }}</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'committees.meetingDetail.recordAttendanceTitle' | translate }}</div>
            <p class="privilege-detail__empty">
              {{ 'committees.meetingDetail.recordAttendanceHint' | translate }}
            </p>

            @if (members().length === 0) {
              <p class="privilege-detail__empty">{{ 'committees.meetingDetail.noMembers' | translate }}</p>
            } @else {
              <div class="privilege-detail__list">
                @for (m of members(); track m.id) {
                  <label class="master-data-page__toggle">
                    <input
                      type="checkbox"
                      [checked]="isSelected(m.employeeId)"
                      [disabled]="isAlreadyRecorded(m.employeeId)"
                      (change)="toggleAttendee(m.employeeId)"
                    />
                    {{ m.employeeName }} ({{ memberRoleLabel(m.role) }}) @if (isAlreadyRecorded(m.employeeId)) { — {{ 'committees.meetingDetail.recorded' | translate }} }
                  </label>
                }
              </div>
            }

            <div class="master-data-page__form-actions">
              <gl-button [loading]="recordingAttendance()" [disabled]="d.meeting.status === 'Cancelled'" (pressed)="recordAttendance()">
                {{ 'committees.meetingDetail.recordAttendanceButton' | translate }}
              </gl-button>
            </div>
          </section>

          @if (d.meeting.status === 'Held') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'committees.meetingDetail.recordDecisionTitle' | translate }}</div>

              <div class="contract-form__row">
                <gl-input
                  [label]="'committees.meetingDetail.caseReferenceType' | translate"
                  [(ngModel)]="caseReferenceTypeInput"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'committees.meetingDetail.caseReferenceTypePlaceholder' | translate"
                />
                <gl-input
                  [label]="'committees.meetingDetail.caseReferenceId' | translate"
                  [(ngModel)]="caseReferenceIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'committees.meetingDetail.caseReferenceIdPlaceholder' | translate"
                />
              </div>
              <gl-input [multiline]="true" [label]="'committees.meetingDetail.decisionSummary' | translate" [(ngModel)]="decisionSummaryInput" [ngModelOptions]="{ standalone: true }" />
              <div class="contract-form__row">
                <label class="master-data-page__field">
                  {{ 'committees.meetingDetail.outcome' | translate }}
                  <select class="master-data-page__select" [(ngModel)]="decisionOutcomeInput" [ngModelOptions]="{ standalone: true }">
                    @for (o of decisionOutcomeOptions(); track o.value) {
                      <option [ngValue]="o.value">{{ o.label }}</option>
                    }
                  </select>
                </label>
                <label class="master-data-page__field">
                  {{ 'committees.meetingDetail.recordedBy' | translate }} <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" [(ngModel)]="recordedByEmployeeIdInput" [ngModelOptions]="{ standalone: true }">
                    <option [ngValue]="null">{{ 'committees.meetingDetail.selectMember' | translate }}</option>
                    @for (m of members(); track m.id) {
                      <option [ngValue]="m.employeeId">{{ m.employeeName }} ({{ memberRoleLabel(m.role) }})</option>
                    }
                  </select>
                </label>
              </div>

              <div class="master-data-page__form-actions">
                <gl-button
                  [loading]="recordingDecision()"
                  [disabled]="!caseReferenceTypeInput || !caseReferenceIdInput || !decisionSummaryInput || !recordedByEmployeeIdInput"
                  (pressed)="recordDecision()"
                >
                  {{ 'committees.meetingDetail.recordDecisionButton' | translate }}
                </gl-button>
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'committees.meetingDetail.decisionsRecordedTitle' | translate }}</div>

            @if (decisions().length === 0) {
              <p class="privilege-detail__empty">{{ 'committees.meetingDetail.noDecisions' | translate }}</p>
            } @else {
              <div class="privilege-detail__list">
                @for (dec of decisions(); track dec.id) {
                  <div class="privilege-detail__item">
                    <div class="privilege-detail__item-header">
                      <span>
                        <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(dec.decisionOutcome)">{{ decisionOutcomeLabel(dec.decisionOutcome) }}</span>
                        — {{ dec.caseReferenceType }} ({{ dec.caseReferenceId }})
                      </span>
                      <span>{{ dec.decidedAt.substring(0, 10) }}</span>
                    </div>
                    <span>{{ dec.decisionSummary }}</span>
                    <span class="privilege-detail__empty">{{ 'committees.meetingDetail.recordedByPrefix' | translate }} {{ dec.recordedByEmployeeName }}</span>
                  </div>
                }
              </div>
            }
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
export class CommitteeMeetingDetailPage {
  private readonly committeeService = inject(CommitteeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly decisionOutcomeOptions = computed(() => {
    this.translate.currentLang();
    return COMMITTEE_DECISION_OUTCOMES.map((o) => ({ value: o.value, label: this.translate.instant(`committees.decisionOutcomes.${o.translationKey}`) }));
  });
  protected readonly detail = signal<CommitteeMeetingDetail | null>(null);
  protected readonly members = signal<CommitteeMember[]>([]);
  protected readonly decisions = signal<CommitteeDecision[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly recordingAttendance = signal(false);
  protected readonly recordingDecision = signal(false);
  protected readonly badgeTone = statusBadgeTone;

  protected caseReferenceTypeInput = '';
  protected caseReferenceIdInput = '';
  protected decisionSummaryInput = '';
  protected decisionOutcomeInput = 1;
  protected recordedByEmployeeIdInput: string | null = null;

  private meetingId!: string;
  private selectedAttendeeIds = new Set<string>();
  private alreadyRecordedIds = new Set<string>();

  constructor() {
    this.route.paramMap.subscribe((params) => {
      const id = params.get('meetingId');

      if (id) {
        this.meetingId = id;
        this.load();
      }
    });
  }

  protected isSelected(employeeId: string): boolean {
    return this.selectedAttendeeIds.has(employeeId);
  }

  protected isAlreadyRecorded(employeeId: string): boolean {
    return this.alreadyRecordedIds.has(employeeId);
  }

  protected toggleAttendee(employeeId: string): void {
    if (this.isAlreadyRecorded(employeeId)) {
      return;
    }

    if (this.selectedAttendeeIds.has(employeeId)) {
      this.selectedAttendeeIds.delete(employeeId);
    } else {
      this.selectedAttendeeIds.add(employeeId);
    }
  }

  private load(): void {
    this.committeeService.getMeetingById(this.meetingId).subscribe({
      next: (detail) => {
        this.detail.set(detail);
        this.alreadyRecordedIds = new Set(detail.attendees.map((a) => a.employeeId));
        this.selectedAttendeeIds = new Set(this.alreadyRecordedIds);

        this.committeeService.getById(detail.meeting.committeeId).subscribe({
          next: (committee) => this.members.set(committee.members.filter((m) => m.isActive)),
          error: (error: AppError) => this.toastService.error(error.detail),
        });
      },
      error: (error: AppError) => this.toastService.error(error.detail),
    });

    this.committeeService.listDecisions(this.meetingId, 1, 100).subscribe({
      next: (page) => this.decisions.set([...page.items]),
      error: (error: AppError) => this.toastService.error(error.detail),
    });
  }

  protected hold(): void {
    this.actionLoading.set(true);

    this.committeeService.holdMeeting(this.meetingId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('committees.toast.meetingHeld'));
        this.actionLoading.set(false);
        this.load();
      },
      error: (error: AppError) => {
        this.toastService.error(error.detail);
        this.actionLoading.set(false);
      },
    });
  }

  protected cancel(): void {
    this.actionLoading.set(true);

    this.committeeService.cancelMeeting(this.meetingId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('committees.toast.meetingCancelled'));
        this.actionLoading.set(false);
        this.load();
      },
      error: (error: AppError) => {
        this.toastService.error(error.detail);
        this.actionLoading.set(false);
      },
    });
  }

  protected recordAttendance(): void {
    this.recordingAttendance.set(true);

    this.committeeService.recordAttendance(this.meetingId, [...this.selectedAttendeeIds]).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('committees.toast.attendanceRecorded'));
        this.recordingAttendance.set(false);
        this.load();
      },
      error: (error: AppError) => {
        this.toastService.error(error.detail);
        this.recordingAttendance.set(false);
      },
    });
  }

  protected recordDecision(): void {
    if (!this.caseReferenceTypeInput || !this.caseReferenceIdInput || !this.decisionSummaryInput || !this.recordedByEmployeeIdInput) {
      return;
    }

    this.recordingDecision.set(true);

    this.committeeService
      .recordDecision(
        this.meetingId,
        {
          caseReferenceType: this.caseReferenceTypeInput,
          caseReferenceId: this.caseReferenceIdInput,
          decisionSummary: this.decisionSummaryInput,
          decisionOutcome: this.decisionOutcomeInput,
          recordedByEmployeeId: this.recordedByEmployeeIdInput,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('committees.toast.decisionRecorded'));
          this.recordingDecision.set(false);
          this.caseReferenceTypeInput = '';
          this.caseReferenceIdInput = '';
          this.decisionSummaryInput = '';
          this.decisionOutcomeInput = 1;
          this.recordedByEmployeeIdInput = null;
          this.load();
        },
        error: (error: AppError) => {
          // A real, expected rejection (e.g. CommitteeMeeting.QuorumNotMet) -- surface the backend's
          // actual message rather than a generic failure, per RecordCommitteeDecisionCommandHandler's
          // genuine quorum/held-state gate.
          this.toastService.error(error.detail);
          this.recordingDecision.set(false);
        },
      });
  }

  protected memberRoleLabel(name: string): string {
    const role = COMMITTEE_MEMBER_ROLES.find((r) => r.name === name);
    return role ? this.translate.instant(`committees.memberRoles.${role.translationKey}`) : name;
  }

  protected meetingStatusLabel(name: string): string {
    const status = COMMITTEE_MEETING_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`committees.meetingStatuses.${status.translationKey}`) : name;
  }

  protected decisionOutcomeLabel(name: string): string {
    const outcome = COMMITTEE_DECISION_OUTCOMES.find((o) => o.name === name);
    return outcome ? this.translate.instant(`committees.decisionOutcomes.${outcome.translationKey}`) : name;
  }
}
