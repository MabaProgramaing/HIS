import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { EssService } from '../ess/ess.service';
import { CANCELLABLE_LOAN_STATUSES, EmployeeLoan, LOAN_STATUSES, LOAN_TYPES } from './loans.models';
import { LoanService } from './loans.service';

@Component({
  selector: 'his-hr-loan-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (loan(); as l) {
        <div class="contract-form">
          <h1>{{ l.employeeName }} — {{ typeLabels()[l.loanType] ?? l.loanType }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(l.status)">{{ statusLabels()[l.status] ?? l.status }}</span>
            </span>
            <div class="contract-form__status-actions">
              @if (l.status === 'Approved') {
                <gl-button [loading]="actionLoading()" (pressed)="disburse()">{{ 'loans.detail.disburse' | translate }}</gl-button>
              }
              @if (isCancellable(l.status)) {
                <gl-button variant="danger" [loading]="cancelLoading()" [disabled]="!cancelReasonInput" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (l.status === 'PendingApproval') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'loans.detail.decisionTitle' | translate }}</div>
              <p>{{ 'loans.detail.approvingAs' | translate }} <strong>{{ myEmployeeName() ?? '—' }}</strong></p>
              @if (!myEmployeeId()) {
                <p>{{ 'loans.detail.approverNotLinked' | translate }}</p>
              }
              <div class="contract-form__row">
                <gl-input [multiline]="true"
                  [label]="'loans.detail.rejectionReason' | translate"
                  [(ngModel)]="rejectReasonInput"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'loans.detail.rejectionReasonPlaceholder' | translate"
                />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [disabled]="!myEmployeeId()" [loading]="actionLoading()" (pressed)="approve()">{{ 'loans.detail.approve' | translate }}</gl-button>
                <gl-button variant="danger" [disabled]="!rejectReasonInput" [loading]="actionLoading()" (pressed)="reject()">{{ 'loans.detail.reject' | translate }}</gl-button>
              </div>
            </section>
          }

          @if (isCancellable(l.status)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'loans.detail.cancelReasonTitle' | translate }}</div>
              <gl-input [multiline]="true" [label]="'loans.detail.reason' | translate" [required]="true" [(ngModel)]="cancelReasonInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          @if (l.status === 'Active') {
            <section class="contract-form__card">
              <p class="privilege-detail__empty">{{ 'loans.detail.activeNotice' | translate }}</p>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'loans.detail.detailsTitle' | translate }}</div>
            <p>{{ 'loans.detail.principal' | translate }}: {{ l.principal }}</p>
            @if (l.interestRate !== null) { <p>{{ 'loans.detail.interestRate' | translate }}: {{ l.interestRate }}%</p> }
            <p>{{ 'loans.detail.numberOfInstallments' | translate }}: {{ l.numberOfInstallments }}</p>
            <p>{{ 'loans.detail.totalRepayable' | translate }}: {{ l.totalRepayable }}</p>
            <p>{{ 'loans.detail.monthlyInstallment' | translate }}: {{ l.monthlyInstallment }}</p>
            <p>{{ 'loans.detail.balance' | translate }}: {{ l.balance }}</p>
            <p>{{ 'loans.detail.startDate' | translate }}: {{ l.startDate }}</p>
            @if (l.reason) { <p>{{ 'loans.detail.reason' | translate }}: {{ l.reason }}</p> }
            @if (l.approvedBy) { <p>{{ 'loans.detail.approvedBy' | translate }}: {{ l.approvedBy }} ({{ l.approvedAt?.substring(0, 10) }})</p> }
            @if (l.disbursedAt) { <p>{{ 'loans.detail.disbursedAt' | translate }}: {{ l.disbursedAt.substring(0, 10) }}</p> }
            @if (l.rejectionReason) { <p>{{ 'loans.detail.rejectionReason' | translate }}: {{ l.rejectionReason }}</p> }
            @if (l.cancellationReason) { <p>{{ 'loans.detail.cancellationReason' | translate }}: {{ l.cancellationReason }}</p> }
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
export class LoanDetailPage {
  private readonly loanService = inject(LoanService);
  private readonly essService = inject(EssService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly loan = signal<EmployeeLoan | null>(null);
  protected readonly myEmployeeId = signal<string | null>(null);
  protected readonly myEmployeeName = signal<string | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly cancelLoading = signal(false);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(LOAN_STATUSES.map((s) => [s.name, this.translate.instant(`loans.statuses.${s.translationKey}`)]));
  });

  protected readonly typeLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(LOAN_TYPES.map((t) => [t.name, this.translate.instant(`loans.types.${t.translationKey}`)]));
  });

  protected rejectReasonInput = '';
  protected cancelReasonInput = '';

  private loanId!: string;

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
        this.loanId = id;
        this.load();
      }
    });
  }

  protected isCancellable(status: string): boolean {
    return CANCELLABLE_LOAN_STATUSES.includes(status);
  }

  private load(): void {
    this.rejectReasonInput = '';
    this.cancelReasonInput = '';
    this.loanService.getById(this.loanId).subscribe((loan) => this.loan.set(loan));
  }

  private runLifecycleAction(request$: Observable<void>, successMessage: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('loans.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected disburse(): void {
    this.runLifecycleAction(this.loanService.disburse(this.loanId), this.translate.instant('loans.toast.disbursed'));
  }

  protected approve(): void {
    const approverId = this.myEmployeeId();

    if (!approverId) {
      return;
    }

    this.runLifecycleAction(this.loanService.approve(this.loanId, approverId), this.translate.instant('loans.toast.approved'));
  }

  protected reject(): void {
    if (!this.rejectReasonInput) {
      return;
    }

    this.runLifecycleAction(this.loanService.reject(this.loanId, this.rejectReasonInput), this.translate.instant('loans.toast.rejected'));
  }

  protected cancel(): void {
    if (!this.cancelReasonInput) {
      return;
    }

    this.cancelLoading.set(true);

    this.loanService.cancel(this.loanId, this.cancelReasonInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('loans.toast.cancelled'));
        this.cancelLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('loans.toast.cancelFailed'));
        this.cancelLoading.set(false);
      },
    });
  }
}
