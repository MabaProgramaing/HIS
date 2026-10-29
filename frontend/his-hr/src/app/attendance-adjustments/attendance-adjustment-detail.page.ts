import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { EssService } from '../ess/ess.service';
import { ADJUSTMENT_TYPES, AttendanceAdjustmentApproval, AttendanceAdjustmentRequest } from './attendance-adjustment.models';
import { AttendanceAdjustmentService } from './attendance-adjustment.service';

@Component({
  selector: 'his-hr-attendance-adjustment-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (request(); as req) {
        <div class="contract-form">
          <h1>{{ req.employeeName }} — {{ req.attendanceDate }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.type' | translate }}: {{ adjustmentTypeLabel(req.adjustmentType) }}
              &middot; {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(req.status)">{{ statusLabel(req.status) }}</span>
              @if (req.currentStage) { &middot; {{ 'attendanceAdjustments.detail.awaiting' | translate }}: {{ stageLabel(req.currentStage) }} }
            </span>
          </div>

          @if (req.status === 'Pending') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ translate.instant('attendanceAdjustments.detail.decisionTitle', { stage: stageLabel(req.currentStage) }) }}</div>
              <p>{{ 'attendanceAdjustments.detail.approver' | translate }} <strong>{{ myEmployeeName() ?? '—' }}</strong></p>
              @if (!myEmployeeId()) {
                <p>{{ 'attendanceAdjustments.detail.approverNotLinked' | translate }}</p>
              }
              <div class="contract-form__row">
                <gl-input [multiline]="true" [label]="'attendanceAdjustments.detail.comments' | translate" [(ngModel)]="commentsInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [disabled]="!myEmployeeId()" [loading]="actionLoading()" (pressed)="approve()">{{ 'attendanceAdjustments.detail.approve' | translate }}</gl-button>
                <gl-button variant="danger" [disabled]="!myEmployeeId()" [loading]="actionLoading()" (pressed)="reject()">{{ 'attendanceAdjustments.detail.reject' | translate }}</gl-button>
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'attendanceAdjustments.detail.requestedTimesTitle' | translate }}</div>
            <p>{{ 'attendanceAdjustments.detail.checkIn' | translate }}: {{ req.requestedCheckInAt ?? translate.instant('attendanceAdjustments.detail.unchanged') }}</p>
            <p>{{ 'attendanceAdjustments.detail.checkOut' | translate }}: {{ req.requestedCheckOutAt ?? translate.instant('attendanceAdjustments.detail.unchanged') }}</p>
            <div class="contract-form__section-title">{{ 'attendanceAdjustments.detail.reasonTitle' | translate }}</div>
            <p>{{ req.reason }}</p>
          </section>

          @if (approvals().length > 0) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'attendanceAdjustments.detail.historyTitle' | translate }}</div>
              <div class="privilege-detail__list">
                @for (a of approvals(); track a.id) {
                  <div class="privilege-detail__item">
                    <span>
                      <strong>{{ stageLabel(a.stage) }}</strong> —
                      {{ translate.instant('attendanceAdjustments.detail.decidedBy', { decision: decisionLabel(a.decision), name: a.approverName, date: a.decidedAt.substring(0, 10) }) }}
                      @if (a.comments) { — {{ a.comments }} }
                    </span>
                  </div>
                }
              </div>
            </section>
          }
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
export class AttendanceAdjustmentDetailPage {
  private readonly adjustmentService = inject(AttendanceAdjustmentService);
  private readonly essService = inject(EssService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  private readonly statusTranslationKeys: Record<string, string> = { Pending: 'pending', Applied: 'applied', Rejected: 'rejected' };
  private readonly stageTranslationKeys: Record<string, string> = { ManagerReview: 'managerReview', HrReview: 'hrReview' };
  private readonly decisionTranslationKeys: Record<string, string> = { Approved: 'approved', Rejected: 'rejected' };

  protected readonly request = signal<AttendanceAdjustmentRequest | null>(null);
  protected readonly approvals = signal<AttendanceAdjustmentApproval[]>([]);
  protected readonly myEmployeeId = signal<string | null>(null);
  protected readonly myEmployeeName = signal<string | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly badgeTone = statusBadgeTone;

  protected commentsInput = '';

  private requestId!: string;

  constructor() {
    this.essService.getProfile().subscribe({
      next: (me) => {
        this.myEmployeeId.set(me.id);
        this.myEmployeeName.set(me.fullName);
      },
      error: () => {
        this.myEmployeeId.set(null);
        this.myEmployeeName.set(null);
      },
    });

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.requestId = id;
        this.load();
      }
    });
  }

  protected statusLabel(status: string): string {
    const key = this.statusTranslationKeys[status];
    return key ? this.translate.instant(`attendanceAdjustments.statuses.${key}`) : status;
  }

  protected stageLabel(stage: string | null): string {
    if (!stage) {
      return '';
    }

    const key = this.stageTranslationKeys[stage];
    return key ? this.translate.instant(`attendanceAdjustments.stages.${key}`) : stage;
  }

  protected decisionLabel(decision: string): string {
    const key = this.decisionTranslationKeys[decision];
    return key ? this.translate.instant(`attendanceAdjustments.decisions.${key}`) : decision;
  }

  protected adjustmentTypeLabel(type: string): string {
    const found = ADJUSTMENT_TYPES.find((t) => t.name === type);
    return found ? this.translate.instant(`attendanceAdjustments.types.${found.translationKey}`) : type;
  }

  private load(): void {
    this.adjustmentService.getById(this.requestId).subscribe((request) => this.request.set(request));
    this.adjustmentService.listApprovals(this.requestId).subscribe((approvals) => this.approvals.set([...approvals]));
  }

  protected approve(): void {
    const approverId = this.myEmployeeId();

    if (!approverId) {
      return;
    }

    this.actionLoading.set(true);

    this.adjustmentService.approve(this.requestId, approverId, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('attendanceAdjustments.toast.approvalRecorded'));
        this.actionLoading.set(false);
        this.commentsInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('attendanceAdjustments.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected reject(): void {
    const approverId = this.myEmployeeId();

    if (!approverId) {
      return;
    }

    this.actionLoading.set(true);

    this.adjustmentService.reject(this.requestId, approverId, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('attendanceAdjustments.toast.requestRejected'));
        this.actionLoading.set(false);
        this.commentsInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('attendanceAdjustments.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }
}
