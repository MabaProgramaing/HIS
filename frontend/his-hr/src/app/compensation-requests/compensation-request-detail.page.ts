import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CANCELLABLE_COMPENSATION_REQUEST_STATUSES, CompensationChangeRequest, CompensationChangeRequestApproval } from './compensation-requests.models';
import { CompensationRequestService } from './compensation-requests.service';

@Component({
  selector: 'his-hr-compensation-request-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (request(); as r) {
        <div class="contract-form">
          <h1>{{ r.employeeName }} — {{ r.changeType }}</h1>

          <div class="contract-form__status-bar">
            <span>
              Status: <strong>{{ r.status }}</strong>
              @if (r.currentStage) { &middot; Awaiting: {{ r.currentStage }} }
            </span>
            <div class="contract-form__status-actions">
              @if (r.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="submit()">Submit</gl-button>
              }
              @if (isCancellable(r.status)) {
                <gl-button variant="danger" [loading]="cancelLoading()" (pressed)="cancel()">Cancel Request</gl-button>
              }
            </div>
          </div>

          @if (r.status === 'Pending') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Decision ({{ r.currentStage }})</div>
              <div class="contract-form__row">
                <label class="contract-form__field" for="compensation-approver">
                  Approving As <span aria-hidden="true">*</span>
                  <p-select
                    inputId="compensation-approver"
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
              <gl-input label="Reason" [(ngModel)]="cancelReasonInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Current Salary: {{ r.currentSalary }}</p>
            <p>Proposed Salary: {{ r.proposedSalary }}</p>
            <p>Effective Date: {{ r.effectiveDate }}</p>
            @if (r.justification) { <p>Justification: {{ r.justification }}</p> }
            @if (r.performanceScore !== null) { <p>Performance Score: {{ r.performanceScore }}</p> }
            @if (r.departmentBudgetAmount !== null) { <p>Department Budget Amount: {{ r.departmentBudgetAmount }}</p> }
            @if (r.rejectionReason) { <p>Rejection reason: {{ r.rejectionReason }}</p> }
            @if (r.cancelledReason) { <p>Cancellation reason: {{ r.cancelledReason }}</p> }
            @if (r.resultingContractId) { <p>Resulting contract created.</p> }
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
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class CompensationRequestDetailPage {
  private readonly requestService = inject(CompensationRequestService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly request = signal<CompensationChangeRequest | null>(null);
  protected readonly approvals = signal<CompensationChangeRequestApproval[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly cancelLoading = signal(false);

  protected approverIdInput: string | null = null;
  protected commentsInput = '';
  protected cancelReasonInput = '';

  private requestId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.requestId = id;
        this.load();
      }
    });
  }

  protected isCancellable(status: string): boolean {
    return CANCELLABLE_COMPENSATION_REQUEST_STATUSES.includes(status);
  }

  private load(): void {
    this.approverIdInput = null;
    this.commentsInput = '';
    this.cancelReasonInput = '';
    this.requestService.getById(this.requestId).subscribe((request) => this.request.set(request));
    this.requestService.listApprovals(this.requestId).subscribe((approvals) => this.approvals.set([...approvals]));
  }

  protected submit(): void {
    this.runLifecycleAction(this.requestService.submit(this.requestId), 'Compensation request submitted.');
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

  protected approve(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.actionLoading.set(true);

    this.requestService.approve(this.requestId, this.approverIdInput, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success('Compensation request approved.');
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected reject(): void {
    if (!this.approverIdInput || !this.commentsInput) {
      return;
    }

    this.actionLoading.set(true);

    this.requestService.reject(this.requestId, this.approverIdInput, this.commentsInput).subscribe({
      next: () => {
        this.toastService.success('Compensation request rejected.');
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected cancel(): void {
    this.cancelLoading.set(true);

    this.requestService.cancel(this.requestId, this.cancelReasonInput || null).subscribe({
      next: () => {
        this.toastService.success('Compensation request cancelled.');
        this.cancelLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('This request can no longer be cancelled.');
        this.cancelLoading.set(false);
      },
    });
  }
}
