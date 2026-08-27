import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { LeaveRequest, LeaveRequestApproval } from './leave-requests.models';
import { LeaveRequestService } from './leave-requests.service';

@Component({
  selector: 'his-hr-leave-request-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (request(); as req) {
        <div class="contract-form">
          <h1>{{ req.employeeName }} — {{ req.leaveTypeName }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ req.startDate }} – {{ req.endDate }} ({{ req.totalDays }} day(s)@if (req.isHalfDay) { , half day })
              &middot; Status: <strong>{{ req.status }}</strong>
              @if (req.currentStage) { &middot; Awaiting: {{ req.currentStage }} }
            </span>

            @if (req.status === 'Pending' || (req.status === 'Approved' && !hasStarted(req))) {
              <div class="contract-form__status-actions">
                <gl-button variant="secondary" [loading]="cancelLoading()" (pressed)="cancel()">Cancel Request</gl-button>
              </div>
            }
          </div>

          @if (req.status === 'Pending') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Decision ({{ req.currentStage }})</div>
              <div class="contract-form__row">
                <label class="contract-form__field" for="leave-request-approver">
                  Approver <span aria-hidden="true">*</span>
                  <p-select
                    inputId="leave-request-approver"
                    [(ngModel)]="approverIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    placeholder="Select approver..."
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

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            @if (req.reason) { <p>Reason: {{ req.reason }}</p> }
            @if (req.attachmentDocumentId) { <p>Attachment: {{ req.attachmentDocumentId }}</p> }
            @if (req.rejectionReason) { <p>Rejection reason: {{ req.rejectionReason }}</p> }
            @if (req.cancelledAt) { <p>Cancelled at {{ req.cancelledAt.substring(0, 16) }}@if (req.cancelledReason) { — {{ req.cancelledReason }} }</p> }
          </section>

          @if (approvals().length > 0) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Approval History</div>
              <div class="privilege-detail__list">
                @for (a of approvals(); track a.id) {
                  <div class="privilege-detail__item">
                    <span><strong>{{ a.stage }}</strong> — {{ a.decision }} by {{ a.approverName }} ({{ a.decidedAt.substring(0, 10) }})@if (a.comments) { — {{ a.comments }} }</span>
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
export class LeaveRequestDetailPage {
  private readonly leaveRequestService = inject(LeaveRequestService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly request = signal<LeaveRequest | null>(null);
  protected readonly approvals = signal<LeaveRequestApproval[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly cancelLoading = signal(false);

  protected approverIdInput: string | null = null;
  protected commentsInput = '';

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

  protected hasStarted(request: LeaveRequest): boolean {
    return new Date(request.startDate).getTime() <= Date.now();
  }

  private load(): void {
    this.actionLoading.set(false);
    this.cancelLoading.set(false);
    this.approverIdInput = null;
    this.commentsInput = '';
    this.leaveRequestService.getById(this.requestId).subscribe((request) => this.request.set(request));
    this.leaveRequestService.listApprovals(this.requestId).subscribe((approvals) => this.approvals.set([...approvals]));
  }

  protected approve(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.actionLoading.set(true);

    this.leaveRequestService.approve(this.requestId, this.approverIdInput, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success('Leave request approved.');
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this request right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected reject(): void {
    if (!this.approverIdInput || !this.commentsInput) {
      return;
    }

    this.actionLoading.set(true);

    this.leaveRequestService.reject(this.requestId, this.approverIdInput, this.commentsInput).subscribe({
      next: () => {
        this.toastService.success('Leave request rejected.');
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this request right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected cancel(): void {
    this.cancelLoading.set(true);

    this.leaveRequestService.cancel(this.requestId, 'Cancelled via HR portal').subscribe({
      next: () => {
        this.toastService.success('Leave request cancelled.');
        this.load();
      },
      error: () => {
        this.toastService.error('This request can no longer be cancelled.');
        this.cancelLoading.set(false);
      },
    });
  }
}
