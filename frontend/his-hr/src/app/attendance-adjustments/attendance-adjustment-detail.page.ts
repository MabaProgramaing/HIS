import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { AttendanceAdjustmentApproval, AttendanceAdjustmentRequest } from './attendance-adjustment.models';
import { AttendanceAdjustmentService } from './attendance-adjustment.service';

@Component({
  selector: 'his-hr-attendance-adjustment-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (request(); as req) {
        <div class="contract-form">
          <h1>{{ req.employeeName }} — {{ req.attendanceDate }}</h1>

          <div class="contract-form__status-bar">
            <span>Type: {{ req.adjustmentType }} &middot; Status: <strong>{{ req.status }}</strong> @if (req.currentStage) { &middot; Awaiting: {{ req.currentStage }} }</span>
          </div>

          @if (req.status === 'Pending') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Decision ({{ req.currentStage }})</div>
              <div class="contract-form__row">
                <label class="contract-form__field" for="adjustment-approver">
                  Approver <span aria-hidden="true">*</span>
                  <p-select
                    inputId="adjustment-approver"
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
                <gl-input label="Comments" [(ngModel)]="commentsInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="approve()">Approve</gl-button>
                <gl-button variant="danger" [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="reject()">Reject</gl-button>
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Requested Times</div>
            <p>Check-In: {{ req.requestedCheckInAt ?? '— (unchanged)' }}</p>
            <p>Check-Out: {{ req.requestedCheckOutAt ?? '— (unchanged)' }}</p>
            <div class="contract-form__section-title">Reason</div>
            <p>{{ req.reason }}</p>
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
export class AttendanceAdjustmentDetailPage {
  private readonly adjustmentService = inject(AttendanceAdjustmentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly request = signal<AttendanceAdjustmentRequest | null>(null);
  protected readonly approvals = signal<AttendanceAdjustmentApproval[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);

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

  private load(): void {
    this.adjustmentService.getById(this.requestId).subscribe((request) => this.request.set(request));
    this.adjustmentService.listApprovals(this.requestId).subscribe((approvals) => this.approvals.set([...approvals]));
  }

  protected approve(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.actionLoading.set(true);

    this.adjustmentService.approve(this.requestId, this.approverIdInput, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success('Approval recorded.');
        this.actionLoading.set(false);
        this.approverIdInput = null;
        this.commentsInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this request right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected reject(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.actionLoading.set(true);

    this.adjustmentService.reject(this.requestId, this.approverIdInput, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success('Request rejected.');
        this.actionLoading.set(false);
        this.approverIdInput = null;
        this.commentsInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this request right now.');
        this.actionLoading.set(false);
      },
    });
  }
}
