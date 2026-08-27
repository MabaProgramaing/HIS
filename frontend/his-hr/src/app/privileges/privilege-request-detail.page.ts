import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PrivilegeApproval, PrivilegeHistory, PrivilegeRequest } from './privilege.models';
import { PrivilegeService } from './privilege.service';

@Component({
  selector: 'his-hr-privilege-request-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (request(); as req) {
        <div class="contract-form">
          <h1>{{ req.employeeName }} — {{ req.clinicalPrivilegeName }}</h1>

          <div class="contract-form__status-bar">
            <span>Type: {{ req.privilegeType }} &middot; Status: <strong>{{ req.status }}</strong> @if (req.currentApprovalStage) { &middot; Awaiting: {{ req.currentApprovalStage }} }</span>
            <div class="contract-form__status-actions">
              @if (req.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="submit()">Submit for Approval</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="withdraw()">Withdraw</gl-button>
              }
              @if (req.status === 'PendingApproval') {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="withdraw()">Withdraw</gl-button>
              }
            </div>
          </div>

          @if (req.status === 'PendingApproval') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Governance Decision ({{ req.currentApprovalStage }})</div>
              <div class="contract-form__row">
                <label class="contract-form__field" for="privilege-approver">
                  Approver <span aria-hidden="true">*</span>
                  <p-select
                    inputId="privilege-approver"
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
                <gl-button [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="approve()">Approve Stage</gl-button>
                <gl-button variant="danger" [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="reject()">Reject</gl-button>
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Justification</div>
            <p>{{ req.justification }}</p>
            @if (req.supportingEvidence) {
              <div class="contract-form__section-title">Supporting Evidence</div>
              <p>{{ req.supportingEvidence }}</p>
            }
          </section>

          @if (approvals().length > 0) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Approval History</div>
              <div class="privilege-detail__list">
                @for (a of approvals(); track a.id) {
                  <div class="privilege-detail__item">
                    <span><strong>{{ a.stage }}</strong> — {{ a.decision }} by {{ a.approverName }} ({{ a.decidedAt.substring(0, 10) }})</span>
                  </div>
                }
              </div>
            </section>
          }

          @if (req.status === 'Approved') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Privilege Grant</div>
              @if (grants().length === 0) {
                <p class="privilege-detail__empty">No grant found yet.</p>
              } @else {
                <div class="privilege-detail__list">
                  @for (g of grants(); track g.id) {
                    <div class="privilege-detail__item">
                      <div class="privilege-detail__item-header">
                        <span>{{ g.clinicalPrivilegeName }} — effective {{ g.effectiveFrom }}@if (g.effectiveTo) { to {{ g.effectiveTo }} }</span>
                        <strong>{{ g.status }}</strong>
                      </div>
                      <div class="privilege-detail__item-actions">
                        @if (g.status === 'Active') {
                          <gl-button variant="ghost" (pressed)="suspendGrant(g)">Suspend</gl-button>
                          <gl-button variant="ghost" (pressed)="revokeGrant(g)">Revoke</gl-button>
                        }
                        @if (g.status === 'Suspended') {
                          <gl-button variant="ghost" (pressed)="reinstateGrant(g)">Reinstate</gl-button>
                          <gl-button variant="ghost" (pressed)="revokeGrant(g)">Revoke</gl-button>
                        }
                      </div>
                    </div>
                  }
                </div>
              }
            </section>
          }
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: './privilege-request-detail.page.scss',
})
export class PrivilegeRequestDetailPage {
  private readonly privilegeService = inject(PrivilegeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly request = signal<PrivilegeRequest | null>(null);
  protected readonly approvals = signal<PrivilegeApproval[]>([]);
  protected readonly grants = signal<PrivilegeHistory[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);

  protected approverIdInput: string | null = null;
  protected commentsInput = '';

  private requestId: string;

  constructor() {
    this.requestId = this.route.snapshot.paramMap.get('id') as string;
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.load();
  }

  private load(): void {
    this.privilegeService.getRequestById(this.requestId).subscribe((request) => {
      this.request.set(request);

      if (request.status === 'Approved') {
        this.privilegeService.listEmployeeGrants(request.employeeId).subscribe((grants) => {
          this.grants.set(grants.filter((g) => g.privilegeRequestId === this.requestId));
        });
      }
    });

    this.privilegeService.listApprovals(this.requestId).subscribe((approvals) => this.approvals.set([...approvals]));
  }

  protected submit(): void {
    this.runAction(this.privilegeService.submitRequest(this.requestId), 'Submitted for approval.');
  }

  protected withdraw(): void {
    this.runAction(this.privilegeService.withdrawRequest(this.requestId), 'Request withdrawn.');
  }

  protected approve(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.runAction(this.privilegeService.approveRequestStage(this.requestId, this.approverIdInput, this.commentsInput || null), 'Approval recorded.');
  }

  protected reject(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.runAction(this.privilegeService.rejectRequest(this.requestId, this.approverIdInput, this.commentsInput || null), 'Request rejected.');
  }

  protected suspendGrant(grant: PrivilegeHistory): void {
    this.privilegeService.suspendGrant(grant.id).subscribe({
      next: () => {
        this.toastService.success('Grant suspended.');
        this.load();
      },
      error: () => this.toastService.error('Failed to suspend grant.'),
    });
  }

  protected reinstateGrant(grant: PrivilegeHistory): void {
    this.privilegeService.reinstateGrant(grant.id).subscribe({
      next: () => {
        this.toastService.success('Grant reinstated.');
        this.load();
      },
      error: () => this.toastService.error('Failed to reinstate grant.'),
    });
  }

  protected revokeGrant(grant: PrivilegeHistory): void {
    this.privilegeService.revokeGrant(grant.id, new Date().toISOString().substring(0, 10)).subscribe({
      next: () => {
        this.toastService.success('Grant revoked.');
        this.load();
      },
      error: () => this.toastService.error('Failed to revoke grant.'),
    });
  }

  private runAction(request$: import('rxjs').Observable<void>, successMessage: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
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
