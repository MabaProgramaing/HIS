import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { EssService } from '../ess/ess.service';
import { LEAVE_REQUEST_DECISIONS, LEAVE_REQUEST_STAGES, LEAVE_REQUEST_STATUSES, LeaveRequest, LeaveRequestApproval } from './leave-requests.models';
import { LeaveRequestService } from './leave-requests.service';

@Component({
  selector: 'his-hr-leave-request-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (request(); as req) {
        <div class="contract-form">
          <h1>{{ req.employeeName }} — {{ req.leaveTypeName }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ req.startDate }} – {{ req.endDate }} ({{ req.totalDays }} {{ 'leaveRequests.detail.daysUnit' | translate }}@if (req.isHalfDay) { , {{ 'leaveRequests.detail.halfDay' | translate }} })
              &middot; {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(req.status)">{{ statusLabel() }}</span>
              @if (req.currentStage) { &middot; {{ 'leaveRequests.detail.awaiting' | translate }}: {{ stageLabel() }} }
            </span>

            @if (req.status === 'Pending' || (req.status === 'Approved' && !hasStarted(req))) {
              <div class="contract-form__status-actions">
                <gl-button variant="secondary" [loading]="cancelLoading()" (pressed)="cancel()">{{ 'leaveRequests.detail.cancelRequest' | translate }}</gl-button>
              </div>
            }
          </div>

          @if (req.status === 'Pending' && req.isRoutedThroughWorkflowPlatform) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'leaveRequests.detail.decisionSection' | translate: { stage: stageLabel() } }}</div>
              <p>{{ 'leaveRequests.detail.routedThroughWorkflowPlatform' | translate }}</p>
            </section>
          }

          @if (req.status === 'Pending' && !req.isRoutedThroughWorkflowPlatform) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ translate.instant('leaveRequests.detail.decisionSection', { stage: stageLabel() }) }}</div>
              <p>{{ 'leaveRequests.fields.approver' | translate }} <strong>{{ myEmployeeName() ?? '—' }}</strong></p>
              @if (!myEmployeeId()) {
                <p>{{ 'leaveRequests.fields.approverNotLinked' | translate }}</p>
              }
              <div class="contract-form__row">
                <gl-input [multiline]="true" [label]="'leaveRequests.fields.comments' | translate" [(ngModel)]="commentsInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [disabled]="!myEmployeeId()" [loading]="actionLoading()" (pressed)="approve()">{{ 'leaveRequests.detail.approve' | translate }}</gl-button>
                <gl-button variant="danger" [disabled]="!myEmployeeId() || !commentsInput" [loading]="actionLoading()" (pressed)="reject()">{{ 'leaveRequests.detail.reject' | translate }}</gl-button>
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'leaveRequests.detail.detailsSection' | translate }}</div>
            @if (req.reason) { <p>{{ 'leaveRequests.fields.reason' | translate }}: {{ req.reason }}</p> }
            @if (req.attachmentDocumentId) { <p>{{ 'leaveRequests.detail.attachment' | translate }}: {{ req.attachmentDocumentId }}</p> }
            @if (req.rejectionReason) { <p>{{ 'leaveRequests.detail.rejectionReason' | translate }}: {{ req.rejectionReason }}</p> }
            @if (req.cancelledAt) { <p>{{ 'leaveRequests.detail.cancelledAt' | translate }} <bdi>{{ req.cancelledAt | date: 'yyyy-MM-dd HH:mm' }}</bdi>@if (req.cancelledReason) { — {{ req.cancelledReason }} }</p> }
          </section>

          @if (approvals().length > 0) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'leaveRequests.detail.approvalHistorySection' | translate }}</div>
              <div class="privilege-detail__list">
                @for (a of approvalRows(); track a.id) {
                  <div class="privilege-detail__item">
                    <span>
                      <strong>{{ a.stageLabel }}</strong> —
                      <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(a.decision)">{{ a.decisionLabel }}</span>
                      {{ 'leaveRequests.detail.by' | translate }} {{ a.approverName }} ({{ a.decidedAt.substring(0, 10) }})@if (a.comments) { — {{ a.comments }} }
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
export class LeaveRequestDetailPage {
  private readonly leaveRequestService = inject(LeaveRequestService);
  private readonly essService = inject(EssService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly request = signal<LeaveRequest | null>(null);
  protected readonly approvals = signal<LeaveRequestApproval[]>([]);
  protected readonly myEmployeeId = signal<string | null>(null);
  protected readonly myEmployeeName = signal<string | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly cancelLoading = signal(false);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusLabel = computed(() => {
    this.translate.currentLang();
    const req = this.request();
    return req ? this.lookupLabel(LEAVE_REQUEST_STATUSES, req.status, 'leaveRequests.statuses') : '';
  });

  protected readonly stageLabel = computed(() => {
    this.translate.currentLang();
    const req = this.request();
    return req?.currentStage ? this.lookupLabel(LEAVE_REQUEST_STAGES, req.currentStage, 'leaveRequests.stages') : '';
  });

  protected readonly approvalRows = computed(() => {
    this.translate.currentLang();
    return this.approvals().map((a) => ({
      ...a,
      stageLabel: this.lookupLabel(LEAVE_REQUEST_STAGES, a.stage, 'leaveRequests.stages'),
      decisionLabel: this.lookupLabel(LEAVE_REQUEST_DECISIONS, a.decision, 'leaveRequests.decisions'),
    }));
  });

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

  protected hasStarted(request: LeaveRequest): boolean {
    return new Date(request.startDate).getTime() <= Date.now();
  }

  private load(): void {
    this.actionLoading.set(false);
    this.cancelLoading.set(false);
    this.commentsInput = '';
    this.leaveRequestService.getById(this.requestId).subscribe((request) => this.request.set(request));
    this.leaveRequestService.listApprovals(this.requestId).subscribe((approvals) => this.approvals.set([...approvals]));
  }

  protected approve(): void {
    const approverId = this.myEmployeeId();

    if (!approverId) {
      return;
    }

    this.actionLoading.set(true);

    this.leaveRequestService.approve(this.requestId, approverId, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('leaveRequests.toast.approved'));
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('leaveRequests.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected reject(): void {
    const approverId = this.myEmployeeId();

    if (!approverId || !this.commentsInput) {
      return;
    }

    this.actionLoading.set(true);

    this.leaveRequestService.reject(this.requestId, approverId, this.commentsInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('leaveRequests.toast.rejected'));
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('leaveRequests.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected cancel(): void {
    this.cancelLoading.set(true);

    this.leaveRequestService.cancel(this.requestId, this.translate.instant('leaveRequests.detail.cancelledViaPortal')).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('leaveRequests.toast.cancelled'));
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('leaveRequests.toast.cancelFailed'));
        this.cancelLoading.set(false);
      },
    });
  }

  private lookupLabel(entries: ReadonlyArray<{ name: string; translationKey: string }>, name: string, namespace: string): string {
    const match = entries.find((e) => e.name === name);
    return match ? this.translate.instant(`${namespace}.${match.translationKey}`) : name;
  }
}
