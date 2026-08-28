import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import {
  PRIVILEGE_APPROVAL_DECISIONS,
  PRIVILEGE_APPROVAL_STAGES,
  PRIVILEGE_GRANT_STATUSES,
  PRIVILEGE_REQUEST_STATUSES,
  PRIVILEGE_TYPES,
  PrivilegeApproval,
  PrivilegeHistory,
  PrivilegeRequest,
} from './privilege.models';
import { PrivilegeService } from './privilege.service';

@Component({
  selector: 'his-hr-privilege-request-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (request(); as req) {
        <div class="contract-form">
          <h1>{{ req.employeeName }} — {{ req.clinicalPrivilegeName }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'privileges.requestDetail.typeLabel' | translate }} {{ privilegeTypeLabel(req.privilegeType) }} &middot;
              {{ 'privileges.requestDetail.statusLabel' | translate }} <strong>{{ requestStatusLabel(req.status) }}</strong>
              @if (req.currentApprovalStage) { &middot; {{ 'privileges.requestDetail.awaitingLabel' | translate }} {{ approvalStageLabel(req.currentApprovalStage) }} }
            </span>
            <div class="contract-form__status-actions">
              @if (req.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="submit()">{{ 'privileges.requestDetail.submitForApproval' | translate }}</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="withdraw()">{{ 'privileges.requestDetail.withdraw' | translate }}</gl-button>
              }
              @if (req.status === 'PendingApproval') {
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="withdraw()">{{ 'privileges.requestDetail.withdraw' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (req.status === 'PendingApproval') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">
                {{ 'privileges.requestDetail.governanceDecision' | translate }} ({{ approvalStageLabel(req.currentApprovalStage) }})
              </div>
              <div class="contract-form__row">
                <label class="contract-form__field" for="privilege-approver">
                  {{ 'privileges.requestDetail.approver' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="privilege-approver"
                    [(ngModel)]="approverIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    [placeholder]="'privileges.requestDetail.selectApprover' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>
                <gl-input [label]="'privileges.requestDetail.comments' | translate" [(ngModel)]="commentsInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="approve()">{{ 'privileges.requestDetail.approveStage' | translate }}</gl-button>
                <gl-button variant="danger" [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="reject()">{{ 'privileges.requestDetail.reject' | translate }}</gl-button>
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'privileges.requestDetail.justification' | translate }}</div>
            <p>{{ req.justification }}</p>
            @if (req.supportingEvidence) {
              <div class="contract-form__section-title">{{ 'privileges.requestDetail.supportingEvidence' | translate }}</div>
              <p>{{ req.supportingEvidence }}</p>
            }
          </section>

          @if (approvals().length > 0) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'privileges.requestDetail.approvalHistory' | translate }}</div>
              <div class="privilege-detail__list">
                @for (a of approvals(); track a.id) {
                  <div class="privilege-detail__item">
                    <span>
                      <strong>{{ approvalStageLabel(a.stage) }}</strong> — {{ approvalDecisionLabel(a.decision) }}
                      {{ 'privileges.requestDetail.by' | translate }} {{ a.approverName }} ({{ a.decidedAt.substring(0, 10) }})
                    </span>
                  </div>
                }
              </div>
            </section>
          }

          @if (req.status === 'Approved') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'privileges.requestDetail.privilegeGrant' | translate }}</div>
              @if (grants().length === 0) {
                <p class="privilege-detail__empty">{{ 'privileges.requestDetail.noGrantFound' | translate }}</p>
              } @else {
                <div class="privilege-detail__list">
                  @for (g of grants(); track g.id) {
                    <div class="privilege-detail__item">
                      <div class="privilege-detail__item-header">
                        <span>
                          {{ g.clinicalPrivilegeName }} — {{ 'privileges.requestDetail.effectiveFrom' | translate }} {{ g.effectiveFrom }}
                          @if (g.effectiveTo) { {{ 'privileges.requestDetail.effectiveTo' | translate }} {{ g.effectiveTo }} }
                        </span>
                        <strong>{{ grantStatusLabel(g.status) }}</strong>
                      </div>
                      <div class="privilege-detail__item-actions">
                        @if (g.status === 'Active') {
                          <gl-button variant="ghost" (pressed)="suspendGrant(g)">{{ 'privileges.requestDetail.suspend' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="revokeGrant(g)">{{ 'privileges.requestDetail.revoke' | translate }}</gl-button>
                        }
                        @if (g.status === 'Suspended') {
                          <gl-button variant="ghost" (pressed)="reinstateGrant(g)">{{ 'privileges.requestDetail.reinstate' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="revokeGrant(g)">{{ 'privileges.requestDetail.revoke' | translate }}</gl-button>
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
  private readonly translate = inject(TranslateService);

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
    this.runAction(this.privilegeService.submitRequest(this.requestId), 'privileges.toast.submitted');
  }

  protected withdraw(): void {
    this.runAction(this.privilegeService.withdrawRequest(this.requestId), 'privileges.toast.withdrawn');
  }

  protected approve(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.runAction(
      this.privilegeService.approveRequestStage(this.requestId, this.approverIdInput, this.commentsInput || null),
      'privileges.toast.approvalRecorded',
    );
  }

  protected reject(): void {
    if (!this.approverIdInput) {
      return;
    }

    this.runAction(
      this.privilegeService.rejectRequest(this.requestId, this.approverIdInput, this.commentsInput || null),
      'privileges.toast.requestRejected',
    );
  }

  protected suspendGrant(grant: PrivilegeHistory): void {
    this.privilegeService.suspendGrant(grant.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('privileges.toast.grantSuspended'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('privileges.toast.grantSuspendFailed')),
    });
  }

  protected reinstateGrant(grant: PrivilegeHistory): void {
    this.privilegeService.reinstateGrant(grant.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('privileges.toast.grantReinstated'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('privileges.toast.grantReinstateFailed')),
    });
  }

  protected revokeGrant(grant: PrivilegeHistory): void {
    this.privilegeService.revokeGrant(grant.id, new Date().toISOString().substring(0, 10)).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('privileges.toast.grantRevoked'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('privileges.toast.grantRevokeFailed')),
    });
  }

  protected privilegeTypeLabel(name: string): string {
    const type = PRIVILEGE_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`privileges.types.${type.translationKey}`) : name;
  }

  protected requestStatusLabel(name: string): string {
    const status = PRIVILEGE_REQUEST_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`privileges.requestStatuses.${status.translationKey}`) : name;
  }

  protected approvalStageLabel(name: string | null): string {
    if (!name) {
      return '—';
    }

    const stage = PRIVILEGE_APPROVAL_STAGES.find((s) => s.name === name);
    return stage ? this.translate.instant(`privileges.approvalStages.${stage.translationKey}`) : name;
  }

  protected approvalDecisionLabel(name: string): string {
    const decision = PRIVILEGE_APPROVAL_DECISIONS.find((d) => d.name === name);
    return decision ? this.translate.instant(`privileges.approvalDecisions.${decision.translationKey}`) : name;
  }

  protected grantStatusLabel(name: string): string {
    const status = PRIVILEGE_GRANT_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`privileges.grantStatuses.${status.translationKey}`) : name;
  }

  private runAction(request$: import('rxjs').Observable<void>, successKey: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successKey));
        this.actionLoading.set(false);
        this.approverIdInput = null;
        this.commentsInput = '';
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('privileges.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }
}
