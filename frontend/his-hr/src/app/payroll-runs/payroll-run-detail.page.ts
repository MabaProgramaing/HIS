import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Payslip } from '../payslips/payslips.models';
import { PayslipService } from '../payslips/payslips.service';
import { CANCELLABLE_PAYROLL_RUN_STATUSES, PayrollRun, PayrollRunApproval } from './payroll-runs.models';
import { PayrollRunService } from './payroll-runs.service';

const REVERSIBLE_STATUSES = ['Locked', 'BankPaymentGenerated', 'Posted'];

@Component({
  selector: 'his-hr-payroll-run-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (run(); as r) {
        <div class="contract-form">
          <h1>{{ r.payrollRunNumber }}</h1>

          <div class="contract-form__status-bar">
            <span>
              Status: <strong>{{ r.status }}</strong>
              @if (r.currentApprovalStage) { &middot; Awaiting: {{ r.currentApprovalStage }} }
              @if (r.hasExceptions) { &middot; <strong>Has exceptions</strong> }
            </span>
            <div class="contract-form__status-actions">
              @if (r.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="startDataCollection()">Start Data Collection</gl-button>
              }
              @if (r.status === 'DataCollection') {
                <gl-button [loading]="actionLoading()" (pressed)="calculate()">Calculate</gl-button>
              }
              @if (r.status === 'Calculated') {
                <gl-button [loading]="actionLoading()" (pressed)="validate()">Validate</gl-button>
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="calculate()">Recalculate</gl-button>
              }
              @if (r.status === 'Validated') {
                <gl-button [loading]="actionLoading()" (pressed)="completeExceptionReview()">Complete Exception Review</gl-button>
              }
              @if (r.status === 'ExceptionReview') {
                <gl-button [loading]="actionLoading()" (pressed)="submitForApproval()">Submit for Approval</gl-button>
              }
              @if (r.status === 'Finalized') {
                <gl-button [loading]="actionLoading()" (pressed)="lock()">Lock</gl-button>
              }
              @if (r.status === 'BankPaymentGenerated') {
                <gl-button [loading]="actionLoading()" (pressed)="post()">Post</gl-button>
              }
              @if (isCancellable(r.status)) {
                <gl-button variant="danger" [loading]="cancelLoading()" [disabled]="!cancelReasonInput" (pressed)="cancel()">Cancel Run</gl-button>
              }
              @if (isReversible(r.status)) {
                <gl-button variant="danger" [loading]="reverseLoading()" [disabled]="!reversalRunNumberInput || !reverseReasonInput" (pressed)="reverse()">
                  Reverse
                </gl-button>
              }
            </div>
          </div>

          @if (r.status === 'PendingApproval') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Decision ({{ r.currentApprovalStage }})</div>
              <div class="contract-form__row">
                <label class="contract-form__field" for="run-approver">
                  Approving As <span aria-hidden="true">*</span>
                  <p-select
                    inputId="run-approver"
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
                <gl-input label="Comments / Rejection Reason" [(ngModel)]="commentsInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="approve()">Approve</gl-button>
                <gl-button variant="danger" [disabled]="!approverIdInput || !commentsInput" [loading]="actionLoading()" (pressed)="reject()">Reject</gl-button>
              </div>
            </section>
          }

          @if (isCancellable(r.status)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Cancel Reason</div>
              <gl-input label="Reason" [required]="true" [(ngModel)]="cancelReasonInput" [ngModelOptions]="{ standalone: true }" />
            </section>
          }

          @if (isReversible(r.status)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Reverse This Run</div>
              <div class="contract-form__row">
                <gl-input label="Reversal Run Number" [required]="true" [(ngModel)]="reversalRunNumberInput" [ngModelOptions]="{ standalone: true }" />
                <gl-input label="Reason" [required]="true" [(ngModel)]="reverseReasonInput" [ngModelOptions]="{ standalone: true }" />
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Facility: {{ r.facilityName ?? 'All facilities' }}</p>
            <p>Type: {{ r.runType }}</p>
            <p>Pay Period: {{ r.payPeriodStart }} – {{ r.payPeriodEnd }}</p>
            @if (r.exceptionSummary) { <p>Exceptions: {{ r.exceptionSummary }}</p> }
            @if (r.rejectionReason) { <p>Rejection reason: {{ r.rejectionReason }}</p> }
            @if (r.cancellationReason) { <p>Cancellation reason: {{ r.cancellationReason }}</p> }
            @if (r.reversalReason) { <p>Reversal reason: {{ r.reversalReason }}</p> }
          </section>

          @if (approvals().length > 0) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Approval History</div>
              <div class="privilege-detail__list">
                @for (a of approvals(); track a.id) {
                  <div class="privilege-detail__item">
                    <span>
                      <strong>{{ a.stage }}</strong> — {{ a.decision }} by {{ a.approverName }} ({{ a.decidedAt.substring(0, 10) }})
                      @if (a.comments) { — {{ a.comments }} }
                    </span>
                  </div>
                }
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Payslips</div>
            <p-table [value]="payslips()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Employee</th>
                  <th>Gross Earnings</th>
                  <th>Deductions</th>
                  <th>Net Pay</th>
                  <th>Status</th>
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
                <tr><td colspan="5" class="privilege-detail__empty">No payslips generated yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class PayrollRunDetailPage {
  private readonly runService = inject(PayrollRunService);
  private readonly payslipService = inject(PayslipService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly run = signal<PayrollRun | null>(null);
  protected readonly approvals = signal<PayrollRunApproval[]>([]);
  protected readonly payslips = signal<Payslip[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly cancelLoading = signal(false);
  protected readonly reverseLoading = signal(false);

  protected approverIdInput: string | null = null;
  protected commentsInput = '';
  protected cancelReasonInput = '';
  protected reversalRunNumberInput = '';
  protected reverseReasonInput = '';

  private runId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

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

  private load(): void {
    this.approverIdInput = null;
    this.commentsInput = '';
    this.cancelReasonInput = '';
    this.reversalRunNumberInput = '';
    this.reverseReasonInput = '';
    this.runService.getById(this.runId).subscribe((run) => this.run.set(run));
    this.runService.listApprovals(this.runId).subscribe((approvals) => this.approvals.set([...approvals]));
    this.payslipService.list(this.runId, null).subscribe((payslips) => this.payslips.set([...payslips]));
  }

  protected startDataCollection(): void {
    this.runLifecycleAction(this.runService.startDataCollection(this.runId), 'Data collection started.');
  }

  protected calculate(): void {
    this.actionLoading.set(true);

    this.runService.calculate(this.runId).subscribe({
      next: (count) => {
        this.toastService.success(`Calculated ${count} employee(s).`);
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this run right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected validate(): void {
    this.runLifecycleAction(this.runService.validate(this.runId), 'Payroll run validated.');
  }

  protected completeExceptionReview(): void {
    this.runLifecycleAction(this.runService.completeExceptionReview(this.runId), 'Exception review completed.');
  }

  protected submitForApproval(): void {
    this.runLifecycleAction(this.runService.submitForApproval(this.runId), 'Submitted for approval.');
  }

  protected lock(): void {
    this.runLifecycleAction(this.runService.lock(this.runId), 'Payroll run locked.');
  }

  protected post(): void {
    this.runLifecycleAction(this.runService.post(this.runId), 'Payroll run posted.');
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
        this.toastService.error('That action is not valid for this run right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected approve(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.actionLoading.set(true);

    this.runService.approve(this.runId, this.approverIdInput, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success('Payroll run approved.');
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this run right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected reject(): void {
    if (!this.approverIdInput || !this.commentsInput) {
      return;
    }

    this.actionLoading.set(true);

    this.runService.reject(this.runId, this.approverIdInput, this.commentsInput).subscribe({
      next: () => {
        this.toastService.success('Payroll run rejected.');
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this run right now.');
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
        this.toastService.success('Payroll run cancelled.');
        this.load();
      },
      error: () => {
        this.toastService.error('This run can no longer be cancelled.');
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
        this.toastService.success('Payroll run reversed.');
        this.reverseLoading.set(false);
        this.router.navigate(['/payroll-runs', result.id]);
      },
      error: () => {
        this.toastService.error('This run can no longer be reversed.');
        this.reverseLoading.set(false);
      },
    });
  }

  protected openPayslip(payslip: Payslip): void {
    this.router.navigate(['/payslips', payslip.id]);
  }
}
