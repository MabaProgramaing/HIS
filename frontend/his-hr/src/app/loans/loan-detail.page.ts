import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CANCELLABLE_LOAN_STATUSES, EmployeeLoan, LOAN_STATUSES, LOAN_TYPES } from './loans.models';
import { LoanService } from './loans.service';

@Component({
  selector: 'his-hr-loan-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (loan(); as l) {
        <div class="contract-form">
          <h1>{{ l.employeeName }} — {{ typeLabels()[l.loanType] ?? l.loanType }}</h1>

          <div class="contract-form__status-bar">
            <span>{{ 'common.status' | translate }}: <strong>{{ statusLabels()[l.status] ?? l.status }}</strong></span>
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
              <div class="contract-form__row">
                <label class="contract-form__field" for="loan-approver">
                  {{ 'loans.detail.approvingAs' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="loan-approver"
                    [(ngModel)]="approverIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    [placeholder]="'loans.detail.selectEmployeePlaceholder' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>
                <gl-input
                  [label]="'loans.detail.rejectionReason' | translate"
                  [(ngModel)]="rejectReasonInput"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'loans.detail.rejectionReasonPlaceholder' | translate"
                />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="approve()">{{ 'loans.detail.approve' | translate }}</gl-button>
                <gl-button variant="danger" [disabled]="!rejectReasonInput" [loading]="actionLoading()" (pressed)="reject()">{{ 'loans.detail.reject' | translate }}</gl-button>
              </div>
            </section>
          }

          @if (isCancellable(l.status)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'loans.detail.cancelReasonTitle' | translate }}</div>
              <gl-input [label]="'loans.detail.reason' | translate" [required]="true" [(ngModel)]="cancelReasonInput" [ngModelOptions]="{ standalone: true }" />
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
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class LoanDetailPage {
  private readonly loanService = inject(LoanService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly loan = signal<EmployeeLoan | null>(null);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly cancelLoading = signal(false);

  protected readonly statusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(LOAN_STATUSES.map((s) => [s.name, this.translate.instant(`loans.statuses.${s.translationKey}`)]));
  });

  protected readonly typeLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(LOAN_TYPES.map((t) => [t.name, this.translate.instant(`loans.types.${t.translationKey}`)]));
  });

  protected approverIdInput: string | null = null;
  protected rejectReasonInput = '';
  protected cancelReasonInput = '';

  private loanId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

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
    this.approverIdInput = null;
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
    if (!this.approverIdInput) {
      return;
    }

    this.runLifecycleAction(this.loanService.approve(this.loanId, this.approverIdInput), this.translate.instant('loans.toast.approved'));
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
