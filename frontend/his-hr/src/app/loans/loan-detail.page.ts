import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CANCELLABLE_LOAN_STATUSES, EmployeeLoan } from './loans.models';
import { LoanService } from './loans.service';

@Component({
  selector: 'his-hr-loan-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (loan(); as l) {
        <div class="contract-form">
          <h1>{{ l.employeeName }} — {{ l.loanType }}</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ l.status }}</strong></span>
            <div class="contract-form__status-actions">
              @if (l.status === 'Approved') {
                <gl-button [loading]="actionLoading()" (pressed)="disburse()">Disburse</gl-button>
              }
              @if (isCancellable(l.status)) {
                <gl-button variant="danger" [loading]="cancelLoading()" [disabled]="!cancelReasonInput" (pressed)="cancel()">Cancel</gl-button>
              }
            </div>
          </div>

          @if (l.status === 'PendingApproval') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Decision</div>
              <div class="contract-form__row">
                <label class="contract-form__field" for="loan-approver">
                  Approving As <span aria-hidden="true">*</span>
                  <p-select
                    inputId="loan-approver"
                    [(ngModel)]="approverIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    placeholder="Select employee..."
                    [filter]="true"
                    fluid
                  />
                </label>
                <gl-input label="Rejection Reason" [(ngModel)]="rejectReasonInput" [ngModelOptions]="{ standalone: true }" placeholder="only needed to reject" />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="approve()">Approve</gl-button>
                <gl-button variant="danger" [disabled]="!rejectReasonInput" [loading]="actionLoading()" (pressed)="reject()">Reject</gl-button>
              </div>
            </section>
          }

          @if (isCancellable(l.status)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Cancel Reason</div>
              <gl-input label="Reason" [required]="true" [(ngModel)]="cancelReasonInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          @if (l.status === 'Active') {
            <section class="contract-form__card">
              <p class="privilege-detail__empty">Installments deduct automatically from payroll until the loan is fully repaid.</p>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Principal: {{ l.principal }}</p>
            @if (l.interestRate !== null) { <p>Interest Rate: {{ l.interestRate }}%</p> }
            <p>Number of Installments: {{ l.numberOfInstallments }}</p>
            <p>Total Repayable: {{ l.totalRepayable }}</p>
            <p>Monthly Installment: {{ l.monthlyInstallment }}</p>
            <p>Balance: {{ l.balance }}</p>
            <p>Start Date: {{ l.startDate }}</p>
            @if (l.reason) { <p>Reason: {{ l.reason }}</p> }
            @if (l.approvedBy) { <p>Approved by: {{ l.approvedBy }} ({{ l.approvedAt?.substring(0, 10) }})</p> }
            @if (l.disbursedAt) { <p>Disbursed at: {{ l.disbursedAt.substring(0, 10) }}</p> }
            @if (l.rejectionReason) { <p>Rejection reason: {{ l.rejectionReason }}</p> }
            @if (l.cancellationReason) { <p>Cancellation reason: {{ l.cancellationReason }}</p> }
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

  protected readonly loan = signal<EmployeeLoan | null>(null);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly cancelLoading = signal(false);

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
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected disburse(): void {
    this.runLifecycleAction(this.loanService.disburse(this.loanId), 'Loan disbursed.');
  }

  protected approve(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.runLifecycleAction(this.loanService.approve(this.loanId, this.approverIdInput), 'Loan approved.');
  }

  protected reject(): void {
    if (!this.rejectReasonInput) {
      return;
    }

    this.runLifecycleAction(this.loanService.reject(this.loanId, this.rejectReasonInput), 'Loan rejected.');
  }

  protected cancel(): void {
    if (!this.cancelReasonInput) {
      return;
    }

    this.cancelLoading.set(true);

    this.loanService.cancel(this.loanId, this.cancelReasonInput).subscribe({
      next: () => {
        this.toastService.success('Loan cancelled.');
        this.cancelLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('This loan can no longer be cancelled.');
        this.cancelLoading.set(false);
      },
    });
  }
}
