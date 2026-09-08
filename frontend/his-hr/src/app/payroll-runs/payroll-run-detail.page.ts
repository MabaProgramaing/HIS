import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { EssService } from '../ess/ess.service';
import { Payslip } from '../payslips/payslips.models';
import { PayslipService } from '../payslips/payslips.service';
import {
  CANCELLABLE_PAYROLL_RUN_STATUSES,
  PAYROLL_APPROVAL_DECISIONS,
  PAYROLL_APPROVAL_STAGES,
  PAYROLL_RUN_STATUSES,
  PAYROLL_RUN_TYPES,
  PayrollRun,
  PayrollRunApproval,
} from './payroll-runs.models';
import { PayrollRunService } from './payroll-runs.service';

const REVERSIBLE_STATUSES = ['Locked', 'BankPaymentGenerated', 'Posted'];

@Component({
  selector: 'his-hr-payroll-run-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (run(); as r) {
        <div class="contract-form">
          <h1>{{ r.payrollRunNumber }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'payrollRuns.detail.statusLabel' | translate }}
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(r.status)">{{ statusLabel(r.status) }}</span>
              @if (r.currentApprovalStage) { &middot; {{ 'payrollRuns.detail.awaitingLabel' | translate }} {{ stageLabel(r.currentApprovalStage) }} }
              @if (r.hasExceptions) { &middot; <strong>{{ 'payrollRuns.detail.hasExceptions' | translate }}</strong> }
            </span>
            <div class="contract-form__status-actions">
              @if (r.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="startDataCollection()">{{ 'payrollRuns.detail.startDataCollection' | translate }}</gl-button>
              }
              @if (r.status === 'DataCollection') {
                <gl-button [loading]="actionLoading()" (pressed)="calculate()">{{ 'payrollRuns.detail.calculate' | translate }}</gl-button>
              }
              @if (r.status === 'Calculated') {
                <gl-button [loading]="actionLoading()" (pressed)="validate()">{{ 'payrollRuns.detail.validate' | translate }}</gl-button>
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="calculate()">{{ 'payrollRuns.detail.recalculate' | translate }}</gl-button>
              }
              @if (r.status === 'Validated') {
                @if (r.hasExceptions) {
                  <label class="master-data-page__toggle">
                    <input type="checkbox" [(ngModel)]="acknowledgeExceptionsInput" [ngModelOptions]="{ standalone: true }" />
                    {{ 'payrollRuns.detail.acknowledgeExceptions' | translate }}
                  </label>
                }
                <gl-button
                  [disabled]="r.hasExceptions && !acknowledgeExceptionsInput"
                  [loading]="actionLoading()"
                  (pressed)="completeExceptionReview()"
                >{{ 'payrollRuns.detail.completeExceptionReview' | translate }}</gl-button>
              }
              @if (r.status === 'ExceptionReview') {
                <gl-button [loading]="actionLoading()" (pressed)="submitForApproval()">{{ 'payrollRuns.detail.submitForApproval' | translate }}</gl-button>
              }
              @if (r.status === 'Finalized') {
                <gl-button [loading]="actionLoading()" (pressed)="lock()">{{ 'payrollRuns.detail.lock' | translate }}</gl-button>
              }
              @if (r.status === 'BankPaymentGenerated') {
                <gl-button [loading]="actionLoading()" (pressed)="post()">{{ 'payrollRuns.detail.post' | translate }}</gl-button>
              }
              @if (isCancellable(r.status)) {
                <gl-button variant="danger" [loading]="cancelLoading()" [disabled]="!cancelReasonInput" (pressed)="cancel()">
                  {{ 'payrollRuns.detail.cancelRun' | translate }}
                </gl-button>
              }
              @if (isReversible(r.status)) {
                <gl-button variant="danger" [loading]="reverseLoading()" [disabled]="!reversalRunNumberInput || !reverseReasonInput" (pressed)="reverse()">
                  {{ 'payrollRuns.detail.reverse' | translate }}
                </gl-button>
              }
            </div>
          </div>

          <div class="contract-form__tabs" role="tablist">
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'overview'"
              (click)="activeTab.set('overview')"
            >
              <i class="pi pi-info-circle" aria-hidden="true"></i>
              {{ 'payrollRuns.detail.tabs.overview' | translate }}
            </button>
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'history'"
              (click)="activeTab.set('history')"
            >
              <i class="pi pi-history" aria-hidden="true"></i>
              {{ 'payrollRuns.detail.tabs.history' | translate }}
            </button>
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'payslips'"
              (click)="activeTab.set('payslips')"
            >
              <i class="pi pi-money-bill" aria-hidden="true"></i>
              {{ 'payrollRuns.detail.tabs.payslips' | translate }}
            </button>
          </div>

          @if (activeTab() === 'overview') {
            @if (r.status === 'PendingApproval') {
              <section class="contract-form__card">
                <div class="contract-form__section-title">
                  {{ translate.instant('payrollRuns.detail.decisionTitle', { stage: stageLabel(r.currentApprovalStage) }) }}
                </div>
                <p>{{ 'payrollRuns.detail.approvingAs' | translate }} <strong>{{ myEmployeeName() ?? '—' }}</strong></p>
                @if (!myEmployeeId()) {
                  <p>{{ 'payrollRuns.detail.approverNotLinked' | translate }}</p>
                }
                <div class="contract-form__row">
                  <gl-input
                    [label]="'payrollRuns.detail.commentsLabel' | translate"
                    [(ngModel)]="commentsInput"
                    [ngModelOptions]="{ standalone: true }"
                  />
                </div>
                <div class="contract-form__status-actions">
                  <gl-button [disabled]="!myEmployeeId()" [loading]="actionLoading()" (pressed)="approve()">{{ 'payrollRuns.detail.approve' | translate }}</gl-button>
                  <gl-button variant="danger" [disabled]="!myEmployeeId() || !commentsInput" [loading]="actionLoading()" (pressed)="reject()">
                    {{ 'payrollRuns.detail.reject' | translate }}
                  </gl-button>
                </div>
              </section>
            }

            @if (isCancellable(r.status)) {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'payrollRuns.detail.cancelReasonTitle' | translate }}</div>
                <gl-input
                  [label]="'payrollRuns.detail.reasonLabel' | translate"
                  [required]="true"
                  [(ngModel)]="cancelReasonInput"
                  [ngModelOptions]="{ standalone: true }"
                />
              </section>
            }

            @if (isReversible(r.status)) {
              <section class="contract-form__card">
                <div class="contract-form__section-title">{{ 'payrollRuns.detail.reverseTitle' | translate }}</div>
                <div class="contract-form__row">
                  <gl-input
                    [label]="'payrollRuns.detail.reversalRunNumber' | translate"
                    [required]="true"
                    [(ngModel)]="reversalRunNumberInput"
                    [ngModelOptions]="{ standalone: true }"
                  />
                  <gl-input
                    [label]="'payrollRuns.detail.reasonLabel' | translate"
                    [required]="true"
                    [(ngModel)]="reverseReasonInput"
                    [ngModelOptions]="{ standalone: true }"
                  />
                </div>
              </section>
            }

            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'payrollRuns.detail.detailsTitle' | translate }}</div>
              <p>{{ 'payrollRuns.detail.facilityLabel' | translate }} {{ r.facilityName ?? ('payrollRuns.allFacilities' | translate) }}</p>
              <p>{{ 'payrollRuns.detail.typeLabel' | translate }} {{ runTypeLabel(r.runType) }}</p>
              <p>{{ 'payrollRuns.detail.payPeriodLabel' | translate }} {{ r.payPeriodStart }} – {{ r.payPeriodEnd }}</p>
              @if (r.exceptionSummary) { <p>{{ 'payrollRuns.detail.exceptionsLabel' | translate }} {{ r.exceptionSummary }}</p> }
              @if (r.rejectionReason) { <p>{{ 'payrollRuns.detail.rejectionReasonLabel' | translate }} {{ r.rejectionReason }}</p> }
              @if (r.cancellationReason) { <p>{{ 'payrollRuns.detail.cancellationReasonLabel' | translate }} {{ r.cancellationReason }}</p> }
              @if (r.reversalReason) { <p>{{ 'payrollRuns.detail.reversalReasonLabel' | translate }} {{ r.reversalReason }}</p> }
            </section>
          }

          @if (activeTab() === 'history' && approvals().length > 0) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'payrollRuns.detail.approvalHistoryTitle' | translate }}</div>
              <div class="privilege-detail__list">
                @for (a of approvals(); track a.id) {
                  <div class="privilege-detail__item">
                    <span>
                      <strong>{{ stageLabel(a.stage) }}</strong> —
                      <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(a.decision)">{{ decisionLabel(a.decision) }}</span>
                      {{ approvalLineSuffix(a) }}
                      @if (a.comments) { — {{ a.comments }} }
                    </span>
                  </div>
                }
              </div>
            </section>
          }

          @if (activeTab() === 'payslips') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'payrollRuns.detail.payslipsTitle' | translate }}</div>
              <p-table [value]="payslips()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'payrollRuns.detail.columnEmployee' | translate }}</th>
                    <th>{{ 'payrollRuns.detail.columnGrossEarnings' | translate }}</th>
                    <th>{{ 'payrollRuns.detail.columnDeductions' | translate }}</th>
                    <th>{{ 'payrollRuns.detail.columnNetPay' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-p>
                  <tr (click)="openPayslip(p)" class="master-data-page__row">
                    <td>{{ p.employeeName }}</td>
                    <td>{{ p.grossEarnings }}</td>
                    <td>{{ p.totalDeductions }}</td>
                    <td>{{ p.netPay }}</td>
                    <td>{{ p.status }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="5" class="privilege-detail__empty">{{ 'payrollRuns.detail.noPayslips' | translate }}</td></tr>
                </ng-template>
              </p-table>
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
export class PayrollRunDetailPage {
  private readonly runService = inject(PayrollRunService);
  private readonly payslipService = inject(PayslipService);
  private readonly essService = inject(EssService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<'overview' | 'history' | 'payslips'>('overview');
  protected readonly run = signal<PayrollRun | null>(null);
  protected readonly approvals = signal<PayrollRunApproval[]>([]);
  protected readonly payslips = signal<Payslip[]>([]);
  protected readonly myEmployeeId = signal<string | null>(null);
  protected readonly myEmployeeName = signal<string | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly cancelLoading = signal(false);
  protected readonly reverseLoading = signal(false);

  protected readonly badgeTone = statusBadgeTone;

  protected commentsInput = '';
  protected cancelReasonInput = '';
  protected reversalRunNumberInput = '';
  protected reverseReasonInput = '';
  protected acknowledgeExceptionsInput = false;

  private runId!: string;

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
        this.runId = id;
        this.load();
      }
    });
  }

  protected isCancellable(status: string): boolean {
    return CANCELLABLE_PAYROLL_RUN_STATUSES.includes(status);
  }

  protected isReversible(status: string): boolean {
    return REVERSIBLE_STATUSES.includes(status);
  }

  protected statusLabel(status: string): string {
    const s = PAYROLL_RUN_STATUSES.find((x) => x.name === status);
    return s ? this.translate.instant(`payrollRuns.statuses.${s.translationKey}`) : status;
  }

  protected runTypeLabel(name: string): string {
    const type = PAYROLL_RUN_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`payrollRuns.types.${type.translationKey}`) : name;
  }

  protected stageLabel(stage: string | null): string {
    if (!stage) {
      return '';
    }

    const s = PAYROLL_APPROVAL_STAGES.find((x) => x.name === stage);
    return s ? this.translate.instant(`payrollRuns.stages.${s.translationKey}`) : stage;
  }

  protected decisionLabel(decision: string): string {
    const d = PAYROLL_APPROVAL_DECISIONS.find((x) => x.name === decision);
    return d ? this.translate.instant(`payrollRuns.decisions.${d.translationKey}`) : decision;
  }

  /** Renders the "by {{approver}} ({{date}})" tail of `payrollRuns.detail.approvalLine` with the decision
   * word left blank -- the decision itself is shown separately as a colored badge in the template. */
  protected approvalLineSuffix(approval: PayrollRunApproval): string {
    return (
      this.translate.instant('payrollRuns.detail.approvalLine', {
        decision: '',
        approver: approval.approverName,
        date: approval.decidedAt.substring(0, 10),
      }) as string
    ).trimStart();
  }

  private load(): void {
    this.commentsInput = '';
    this.cancelReasonInput = '';
    this.reversalRunNumberInput = '';
    this.reverseReasonInput = '';
    this.acknowledgeExceptionsInput = false;
    this.runService.getById(this.runId).subscribe((run) => this.run.set(run));
    this.runService.listApprovals(this.runId).subscribe((approvals) => this.approvals.set([...approvals]));
    this.payslipService.list(this.runId, null).subscribe((payslips) => this.payslips.set([...payslips]));
  }

  protected startDataCollection(): void {
    this.runLifecycleAction(this.runService.startDataCollection(this.runId), 'payrollRuns.toast.dataCollectionStarted');
  }

  protected calculate(): void {
    this.actionLoading.set(true);

    this.runService.calculate(this.runId).subscribe({
      next: (count) => {
        this.toastService.success(this.translate.instant('payrollRuns.toast.calculated', { count }));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('payrollRuns.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected validate(): void {
    this.runLifecycleAction(this.runService.validate(this.runId), 'payrollRuns.toast.validated');
  }

  protected completeExceptionReview(): void {
    this.runLifecycleAction(
      this.runService.completeExceptionReview(this.runId, this.acknowledgeExceptionsInput),
      'payrollRuns.toast.exceptionReviewCompleted',
    );
  }

  protected submitForApproval(): void {
    this.runLifecycleAction(this.runService.submitForApproval(this.runId), 'payrollRuns.toast.submittedForApproval');
  }

  protected lock(): void {
    this.runLifecycleAction(this.runService.lock(this.runId), 'payrollRuns.toast.locked');
  }

  protected post(): void {
    this.runLifecycleAction(this.runService.post(this.runId), 'payrollRuns.toast.posted');
  }

  private runLifecycleAction(request$: Observable<void>, successMessageKey: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successMessageKey));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('payrollRuns.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected approve(): void {
    const approverId = this.myEmployeeId();

    if (!approverId) {
      return;
    }

    this.actionLoading.set(true);

    this.runService.approve(this.runId, approverId, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('payrollRuns.toast.approved'));
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('payrollRuns.toast.actionInvalid'));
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

    this.runService.reject(this.runId, approverId, this.commentsInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('payrollRuns.toast.rejected'));
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('payrollRuns.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected cancel(): void {
    if (!this.cancelReasonInput) {
      return;
    }

    this.cancelLoading.set(true);

    this.runService.cancel(this.runId, this.cancelReasonInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('payrollRuns.toast.cancelled'));
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('payrollRuns.toast.cancelFailed'));
        this.cancelLoading.set(false);
      },
    });
  }

  protected reverse(): void {
    if (!this.reversalRunNumberInput || !this.reverseReasonInput) {
      return;
    }

    this.reverseLoading.set(true);

    this.runService.reverse(this.runId, this.reversalRunNumberInput, this.reverseReasonInput).subscribe({
      next: (result) => {
        this.toastService.success(this.translate.instant('payrollRuns.toast.reversed'));
        this.reverseLoading.set(false);
        this.router.navigate(['/payroll-runs', result.id]);
      },
      error: () => {
        this.toastService.error(this.translate.instant('payrollRuns.toast.reverseFailed'));
        this.reverseLoading.set(false);
      },
    });
  }

  protected openPayslip(payslip: Payslip): void {
    this.router.navigate(['/payslips', payslip.id]);
  }
}
