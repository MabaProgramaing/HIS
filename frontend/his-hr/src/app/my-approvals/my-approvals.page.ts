import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { EmployeeDirectoryEntry } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PendingWorkflowApproval, WORKFLOW_STEP_DECISIONS } from './my-approvals.models';
import { MyApprovalsService } from './my-approvals.service';

/** Entity types with their own dedicated approve/reject UI -- linked to instead of decided generically here. */
const ENTITY_DETAIL_ROUTES: Record<string, string> = {
  CompensationChangeRequest: '/compensation-requests',
};

@Component({
  selector: 'his-hr-my-approvals-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'myApprovals.title' | translate }}</h1>

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">{{ 'myApprovals.list.title' | translate }}</h2>

          @if (loading()) {
            <p class="master-data-page__empty">{{ 'myApprovals.list.loading' | translate }}</p>
          } @else if (approvals().length === 0) {
            <p class="master-data-page__empty">{{ 'myApprovals.list.empty' | translate }}</p>
          } @else {
            <div class="master-data-page__table-wrap">
              <table class="master-data-page__table">
                <thead>
                  <tr>
                    <th>{{ 'myApprovals.list.entityType' | translate }}</th>
                    <th>{{ 'myApprovals.list.workflowStep' | translate }}</th>
                    <th>{{ 'myApprovals.list.entered' | translate }}</th>
                    <th>{{ 'myApprovals.list.slaDue' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (a of approvals(); track a.workflowStepInstanceId) {
                    <tr>
                      <td>
                        {{ a.entityType }}
                        @if (detailRoute(a); as route) {
                          <br />
                          <a [routerLink]="[route, a.entityId]">{{ 'myApprovals.list.viewDecideThere' | translate }}</a>
                        }
                      </td>
                      <td>{{ a.workflowDefinitionName }} — {{ a.stepName }}</td>
                      <td>{{ a.enteredAt.substring(0, 10) }}</td>
                      <td>
                        @if (a.slaDueAt) {
                          {{ a.slaDueAt.substring(0, 10) }}
                          @if (isOverdue(a.slaDueAt)) {
                            <span class="master-data-page__toggle" style="color: var(--gl-color-danger, #c0392b);">{{ 'myApprovals.list.overdue' | translate }}</span>
                          }
                        } @else {
                          —
                        }
                      </td>
                      <td class="master-data-page__actions-col">
                        @if (activeRowId() === a.workflowStepInstanceId) {
                          <div class="contract-form__row">
                            <label class="contract-form__field">
                              {{ 'myApprovals.list.decision' | translate }}
                              <select class="contract-form__select" [(ngModel)]="decisionInput" [ngModelOptions]="{ standalone: true }">
                                @for (d of decisions(); track d.value) {
                                  <option [ngValue]="d.value">{{ d.label }}</option>
                                }
                              </select>
                            </label>
                            <gl-input
                              [label]="'myApprovals.list.comments' | translate"
                              [(ngModel)]="commentsInput"
                              [ngModelOptions]="{ standalone: true }"
                              [placeholder]="'myApprovals.optionalPlaceholder' | translate"
                            />
                            <gl-button [loading]="decideLoading()" (pressed)="decide(a)">{{ 'myApprovals.list.submit' | translate }}</gl-button>
                            <gl-button variant="secondary" (pressed)="cancelDecision()">{{ 'common.cancel' | translate }}</gl-button>
                          </div>
                        } @else {
                          <gl-button variant="ghost" (pressed)="startDecision(a)">{{ 'myApprovals.list.decideHere' | translate }}</gl-button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">{{ 'myApprovals.delegate.title' | translate }}</h2>
          <p class="master-data-page__empty">
            {{ 'myApprovals.delegate.description' | translate }}
          </p>

          <div class="master-data-page__form">
            <label class="master-data-page__field">
              {{ 'myApprovals.delegate.employee' | translate }} <span aria-hidden="true">*</span>
              <select class="master-data-page__select" [(ngModel)]="delegateEmployeeId" [ngModelOptions]="{ standalone: true }">
                <option [ngValue]="null">{{ 'myApprovals.delegate.selectEmployee' | translate }}</option>
                @for (e of employees(); track e.id) {
                  <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                }
              </select>
            </label>

            <div class="eval-page__row">
              <gl-input
                type="date"
                [label]="'myApprovals.delegate.startDate' | translate"
                [(ngModel)]="delegateStartDate"
                [ngModelOptions]="{ standalone: true }"
                placeholder="YYYY-MM-DD"
              />
              <gl-input
                type="date"
                [label]="'myApprovals.delegate.endDate' | translate"
                [(ngModel)]="delegateEndDate"
                [ngModelOptions]="{ standalone: true }"
                placeholder="YYYY-MM-DD"
              />
            </div>

            <gl-input
              [label]="'myApprovals.delegate.reason' | translate"
              [(ngModel)]="delegateReason"
              [ngModelOptions]="{ standalone: true }"
              [placeholder]="'myApprovals.optionalPlaceholder' | translate"
            />

            <div class="master-data-page__form-actions">
              <gl-button
                [loading]="delegating()"
                [disabled]="!delegateEmployeeId || !delegateStartDate || !delegateEndDate"
                (pressed)="createDelegation()"
              >
                {{ 'myApprovals.delegate.submit' | translate }}
              </gl-button>
            </div>
          </div>
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class MyApprovalsPage {
  private readonly approvalsService = inject(MyApprovalsService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly decisions = computed(() => {
    this.translate.currentLang();
    return WORKFLOW_STEP_DECISIONS.map((d) => ({ value: d.value, label: this.translate.instant(`myApprovals.decisions.${d.translationKey}`) }));
  });
  protected readonly approvals = signal<PendingWorkflowApproval[]>([]);
  protected readonly employees = signal<EmployeeDirectoryEntry[]>([]);
  protected readonly loading = signal(false);

  protected readonly activeRowId = signal<string | null>(null);
  protected readonly decideLoading = signal(false);
  protected decisionInput = 1;
  protected commentsInput = '';

  protected readonly delegating = signal(false);
  protected delegateEmployeeId: string | null = null;
  protected delegateStartDate = '';
  protected delegateEndDate = '';
  protected delegateReason = '';

  constructor() {
    this.employeeService.listDirectory().subscribe({
      next: (entries) => this.employees.set([...entries]),
      error: () => this.employees.set([]),
    });
    this.load();
  }

  protected detailRoute(approval: PendingWorkflowApproval): string | null {
    return ENTITY_DETAIL_ROUTES[approval.entityType] ?? null;
  }

  protected isOverdue(slaDueAt: string): boolean {
    return new Date(slaDueAt).getTime() < Date.now();
  }

  protected startDecision(approval: PendingWorkflowApproval): void {
    this.activeRowId.set(approval.workflowStepInstanceId);
    this.decisionInput = 1;
    this.commentsInput = '';
  }

  protected cancelDecision(): void {
    this.activeRowId.set(null);
  }

  protected decide(approval: PendingWorkflowApproval): void {
    this.decideLoading.set(true);

    this.approvalsService.decide(approval.workflowInstanceId, { decision: this.decisionInput, comments: this.commentsInput || null }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('myApprovals.toast.decided'));
        this.decideLoading.set(false);
        this.activeRowId.set(null);
        this.load();
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('myApprovals.toast.decideFailed'));
        this.decideLoading.set(false);
      },
    });
  }

  protected createDelegation(): void {
    if (!this.delegateEmployeeId || !this.delegateStartDate || !this.delegateEndDate) {
      return;
    }

    this.delegating.set(true);

    this.approvalsService
      .delegate(
        {
          delegateEmployeeId: this.delegateEmployeeId,
          startDate: this.delegateStartDate,
          endDate: this.delegateEndDate,
          reason: this.delegateReason || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('myApprovals.toast.delegated'));
          this.delegating.set(false);
          this.delegateEmployeeId = null;
          this.delegateStartDate = '';
          this.delegateEndDate = '';
          this.delegateReason = '';
        },
        error: (err) => {
          this.toastService.error(err?.title ?? this.translate.instant('myApprovals.toast.delegateFailed'));
          this.delegating.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.approvalsService.listMyPendingApprovals().subscribe({
      next: (approvals) => {
        this.approvals.set([...approvals]);
        this.loading.set(false);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('myApprovals.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
