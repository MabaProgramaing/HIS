import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import {
  CANCELLABLE_COMPENSATION_REQUEST_STATUSES,
  COMPENSATION_APPROVAL_DECISIONS,
  COMPENSATION_CHANGE_TYPES,
  COMPENSATION_REQUEST_STATUSES,
  CompensationChangeRequest,
  CompensationChangeRequestApproval,
} from './compensation-requests.models';
import { CompensationRequestService } from './compensation-requests.service';

@Component({
  selector: 'his-hr-compensation-request-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (request(); as r) {
        <div class="contract-form">
          <h1>{{ r.employeeName }} — {{ changeTypeLabel(r.changeType) }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}: <strong>{{ statusLabel(r.status) }}</strong>
              @if (r.currentStage) { &middot; {{ 'compensationRequests.detail.awaiting' | translate }}: {{ r.currentStage }} }
            </span>
            <div class="contract-form__status-actions">
              @if (r.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="submit()">{{ 'compensationRequests.detail.submit' | translate }}</gl-button>
              }
              @if (isCancellable(r.status)) {
                <gl-button variant="danger" [loading]="cancelLoading()" (pressed)="cancel()">
                  {{ 'compensationRequests.detail.cancelRequest' | translate }}
                </gl-button>
              }
            </div>
          </div>

          @if (r.status === 'Pending') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'compensationRequests.detail.decision' | translate }} ({{ r.currentStage }})</div>
              <div class="contract-form__row">
                <label class="contract-form__field" for="compensation-approver">
                  {{ 'compensationRequests.detail.approvingAs' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="compensation-approver"
                    [(ngModel)]="approverIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    [placeholder]="'compensationRequests.detail.selectEmployeePlaceholder' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>
                <gl-input
                  [label]="'compensationRequests.detail.commentsOrRejectionReason' | translate"
                  [(ngModel)]="commentsInput"
                  [ngModelOptions]="{ standalone: true }"
                />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="approve()">
                  {{ 'compensationRequests.detail.approve' | translate }}
                </gl-button>
                <gl-button variant="danger" [disabled]="!approverIdInput || !commentsInput" [loading]="actionLoading()" (pressed)="reject()">
                  {{ 'compensationRequests.detail.reject' | translate }}
                </gl-button>
              </div>
            </section>
          }

          @if (isCancellable(r.status)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'compensationRequests.detail.cancelReasonTitle' | translate }}</div>
              <gl-input
                [label]="'compensationRequests.detail.reason' | translate"
                [(ngModel)]="cancelReasonInput"
                [ngModelOptions]="{ standalone: true }"
                [placeholder]="'compensationRequests.detail.optionalPlaceholder' | translate"
              />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'compensationRequests.detail.detailsTitle' | translate }}</div>
            <p>{{ 'compensationRequests.detail.currentSalary' | translate }}: {{ r.currentSalary }}</p>
            <p>{{ 'compensationRequests.detail.proposedSalary' | translate }}: {{ r.proposedSalary }}</p>
            <p>{{ 'compensationRequests.detail.effectiveDate' | translate }}: {{ r.effectiveDate }}</p>
            @if (r.justification) { <p>{{ 'compensationRequests.detail.justification' | translate }}: {{ r.justification }}</p> }
            @if (r.performanceScore !== null) { <p>{{ 'compensationRequests.detail.performanceScore' | translate }}: {{ r.performanceScore }}</p> }
            @if (r.departmentBudgetAmount !== null) {
              <p>{{ 'compensationRequests.detail.departmentBudgetAmount' | translate }}: {{ r.departmentBudgetAmount }}</p>
            }
            @if (r.rejectionReason) { <p>{{ 'compensationRequests.detail.rejectionReason' | translate }}: {{ r.rejectionReason }}</p> }
            @if (r.cancelledReason) { <p>{{ 'compensationRequests.detail.cancellationReason' | translate }}: {{ r.cancelledReason }}</p> }
            @if (r.resultingContractId) { <p>{{ 'compensationRequests.detail.resultingContractCreated' | translate }}</p> }
          </section>

          @if (approvals().length > 0) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'compensationRequests.detail.approvalHistoryTitle' | translate }}</div>
              <div class="privilege-detail__list">
                @for (a of approvals(); track a.id) {
                  <div class="privilege-detail__item">
                    <span>
                      <strong>{{ a.stage }}</strong> — {{ decisionLabel(a.decision) }} {{ 'compensationRequests.detail.by' | translate }}
                      {{ a.approverName }} ({{ a.decidedAt.substring(0, 10) }})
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
  private readonly translate = inject(TranslateService);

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

  protected changeTypeLabel(name: string): string {
    const type = COMPENSATION_CHANGE_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`compensationRequests.changeTypes.${type.translationKey}`) : name;
  }

  protected statusLabel(name: string): string {
    const status = COMPENSATION_REQUEST_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`compensationRequests.statuses.${status.translationKey}`) : name;
  }

  protected decisionLabel(name: string): string {
    const decision = COMPENSATION_APPROVAL_DECISIONS.find((d) => d.name === name);
    return decision ? this.translate.instant(`compensationRequests.decisions.${decision.translationKey}`) : name;
  }

  private load(): void {
    this.approverIdInput = null;
    this.commentsInput = '';
    this.cancelReasonInput = '';
    this.requestService.getById(this.requestId).subscribe((request) => this.request.set(request));
    this.requestService.listApprovals(this.requestId).subscribe((approvals) => this.approvals.set([...approvals]));
  }

  protected submit(): void {
    this.runLifecycleAction(this.requestService.submit(this.requestId), this.translate.instant('compensationRequests.toast.submitted'));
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
        this.toastService.error(this.translate.instant('compensationRequests.toast.actionInvalid'));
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
        this.toastService.success(this.translate.instant('compensationRequests.toast.approved'));
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('compensationRequests.toast.actionInvalid'));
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
        this.toastService.success(this.translate.instant('compensationRequests.toast.rejected'));
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('compensationRequests.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected cancel(): void {
    this.cancelLoading.set(true);

    this.requestService.cancel(this.requestId, this.cancelReasonInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('compensationRequests.toast.cancelled'));
        this.cancelLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('compensationRequests.toast.cancelFailed'));
        this.cancelLoading.set(false);
      },
    });
  }
}
