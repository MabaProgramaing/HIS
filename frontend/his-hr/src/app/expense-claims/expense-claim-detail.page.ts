import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { EssService } from '../ess/ess.service';
import {
  CANCELLABLE_EXPENSE_CLAIM_STATUSES,
  EXPENSE_CATEGORIES,
  EXPENSE_CLAIM_STATUSES,
  EXPENSE_REIMBURSEMENT_STATUSES,
  ExpenseClaim,
  ExpenseClaimApproval,
  ExpenseClaimLine,
} from './expense-claims.models';
import { ExpenseClaimService } from './expense-claims.service';

@Component({
  selector: 'his-hr-expense-claim-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    SkeletonComponent,
    ReactiveFormsModule,
    FormsModule,
    SelectModule,
    TableModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (claim(); as c) {
        <div class="contract-form">
          <h1>{{ c.claimNumber }} — {{ c.employeeName }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(c.status)">{{ statusLabels()[c.status] ?? c.status }}</span>
              @if (c.currentStage) { &middot; {{ 'expenseClaims.detail.awaiting' | translate }}: {{ c.currentStage }} }
              &middot; {{ 'expenseClaims.detail.reimbursement' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(c.reimbursementStatus)">{{ reimbursementStatusLabels()[c.reimbursementStatus] ?? c.reimbursementStatus }}</span>
            </span>
            <div class="contract-form__status-actions">
              @if (c.status === 'Draft') {
                <gl-button [disabled]="lines().length === 0" [loading]="actionLoading()" (pressed)="submit()">{{ 'expenseClaims.detail.submit' | translate }}</gl-button>
              }
              @if (c.status === 'Approved') {
                <gl-button [loading]="actionLoading()" (pressed)="reimburse()">{{ 'expenseClaims.detail.markReimbursed' | translate }}</gl-button>
              }
              @if (isCancellable(c.status)) {
                <gl-button variant="danger" [loading]="cancelLoading()" (pressed)="cancel()">{{ 'expenseClaims.detail.cancelClaim' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (c.status === 'Pending') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'expenseClaims.detail.decisionTitle' | translate }} ({{ c.currentStage }})</div>
              <p>{{ 'expenseClaims.detail.approvingAs' | translate }} <strong>{{ myEmployeeName() ?? '—' }}</strong></p>
              @if (!myEmployeeId()) {
                <p>{{ 'expenseClaims.detail.approverNotLinked' | translate }}</p>
              }
              <div class="contract-form__row">
                <gl-input [label]="'expenseClaims.detail.commentsLabel' | translate" [(ngModel)]="commentsInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="contract-form__status-actions">
                <gl-button [disabled]="!myEmployeeId()" [loading]="actionLoading()" (pressed)="approve()">{{ 'expenseClaims.detail.approve' | translate }}</gl-button>
                <gl-button variant="danger" [disabled]="!myEmployeeId() || !commentsInput" [loading]="actionLoading()" (pressed)="reject()">{{ 'expenseClaims.detail.reject' | translate }}</gl-button>
              </div>
            </section>
          }

          @if (isCancellable(c.status)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'expenseClaims.detail.cancelReasonTitle' | translate }}</div>
              <gl-input
                [label]="'expenseClaims.detail.reason' | translate"
                [(ngModel)]="cancelReasonInput"
                [ngModelOptions]="{ standalone: true }"
                [placeholder]="'expenseClaims.detail.optionalPlaceholder' | translate"
              />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'expenseClaims.detail.detailsTitle' | translate }}</div>
            <p>{{ 'expenseClaims.detail.currency' | translate }}: {{ c.currency }}</p>
            <p>{{ 'expenseClaims.detail.totalAmount' | translate }}: {{ c.totalAmount }}</p>
            @if (c.costCenterName) { <p>{{ 'expenseClaims.detail.costCenter' | translate }}: {{ c.costCenterName }}</p> }
            @if (c.reimbursedAt) { <p>{{ 'expenseClaims.detail.reimbursedAt' | translate }}: {{ c.reimbursedAt.substring(0, 10) }}</p> }
            @if (c.rejectionReason) { <p>{{ 'expenseClaims.detail.rejectionReason' | translate }}: {{ c.rejectionReason }}</p> }
            @if (c.cancellationReason) { <p>{{ 'expenseClaims.detail.cancellationReason' | translate }}: {{ c.cancellationReason }}</p> }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'expenseClaims.detail.linesTitle' | translate }}</div>

            <p-table [value]="lines()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'expenseClaims.detail.category' | translate }}</th>
                  <th>{{ 'expenseClaims.detail.amount' | translate }}</th>
                  <th>{{ 'expenseClaims.detail.currency' | translate }}</th>
                  <th>{{ 'expenseClaims.detail.description' | translate }}</th>
                  @if (c.status === 'Draft') { <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th> }
                </tr>
              </ng-template>
              <ng-template #body let-l>
                <tr>
                  <td>{{ categoryLabels()[l.category] ?? l.category }}</td>
                  <td>{{ l.amount }}</td>
                  <td>{{ l.currency }}</td>
                  <td>{{ l.description ?? '—' }}</td>
                  @if (c.status === 'Draft') {
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="removeLine(l)">{{ 'expenseClaims.detail.remove' | translate }}</gl-button>
                    </td>
                  }
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="privilege-detail__empty">{{ 'expenseClaims.detail.noLines' | translate }}</td></tr>
              </ng-template>
            </p-table>

            @if (c.status === 'Draft') {
              <form [formGroup]="lineForm" (ngSubmit)="addLine()" class="master-data-page__form">
                <div class="contract-form__section-title">{{ 'expenseClaims.detail.addLine' | translate }}</div>
                <label class="master-data-page__field" for="claim-line-category">
                  {{ 'expenseClaims.detail.category' | translate }}
                  <p-select
                    inputId="claim-line-category"
                    formControlName="category"
                    [options]="categories()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <div class="eval-page__row">
                  <gl-input [label]="'expenseClaims.detail.amount' | translate" type="number" formControlName="amount" [required]="true" />
                  <gl-input [label]="'expenseClaims.detail.currency' | translate" formControlName="currency" [required]="true" placeholder="e.g. USD" />
                </div>
                <gl-input
                  [label]="'expenseClaims.detail.description' | translate"
                  formControlName="description"
                  [placeholder]="'expenseClaims.detail.optionalPlaceholder' | translate"
                />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingLine()" [disabled]="lineForm.invalid" (pressed)="addLine()">{{ 'expenseClaims.detail.addLine' | translate }}</gl-button>
                </div>
              </form>
            }
          </section>

          @if (approvals().length > 0) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'expenseClaims.detail.approvalHistoryTitle' | translate }}</div>
              <div class="privilege-detail__list">
                @for (a of approvals(); track a.id) {
                  <div class="privilege-detail__item">
                    <span>
                      <strong>{{ a.stage }}</strong> —
                      {{
                        translate.instant('expenseClaims.detail.decisionByApprover', {
                          decision: statusLabels()[a.decision] ?? a.decision,
                          approver: a.approverName,
                          date: a.decidedAt.substring(0, 10)
                        })
                      }}
                      @if (a.comments) { — {{ a.comments }} }
                    </span>
                  </div>
                }
              </div>
            </section>
          }
        </div>
      } @else {
        <div class="contract-form">
          <div class="contract-form__card">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="contract-form__card">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class ExpenseClaimDetailPage {
  private readonly claimService = inject(ExpenseClaimService);
  private readonly essService = inject(EssService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly categories = computed(() => {
    this.translate.currentLang();
    return EXPENSE_CATEGORIES.map((c) => ({ value: c.value, label: this.translate.instant(`expenseClaims.categories.${c.translationKey}`) }));
  });
  protected readonly categoryLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(EXPENSE_CATEGORIES.map((c) => [c.name, this.translate.instant(`expenseClaims.categories.${c.translationKey}`)]));
  });
  protected readonly statusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(EXPENSE_CLAIM_STATUSES.map((s) => [s.name, this.translate.instant(`expenseClaims.statuses.${s.translationKey}`)]));
  });
  protected readonly reimbursementStatusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(
      EXPENSE_REIMBURSEMENT_STATUSES.map((s) => [s.name, this.translate.instant(`expenseClaims.reimbursementStatuses.${s.translationKey}`)]),
    );
  });
  protected readonly claim = signal<ExpenseClaim | null>(null);
  protected readonly lines = signal<ExpenseClaimLine[]>([]);
  protected readonly approvals = signal<ExpenseClaimApproval[]>([]);
  protected readonly myEmployeeId = signal<string | null>(null);
  protected readonly myEmployeeName = signal<string | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly cancelLoading = signal(false);
  protected readonly addingLine = signal(false);
  protected readonly badgeTone = statusBadgeTone;

  protected commentsInput = '';
  protected cancelReasonInput = '';

  protected readonly lineForm = this.formBuilder.nonNullable.group({
    category: [0],
    amount: [0, Validators.required],
    currency: ['USD', [Validators.required, Validators.minLength(3), Validators.maxLength(3)]],
    description: [''],
  });

  private claimId!: string;

  constructor() {
    this.essService.getProfile().subscribe({
      next: (me) => {
        this.myEmployeeId.set(me.id);
        this.myEmployeeName.set(me.fullName);
      },
      error: () => {
        this.myEmployeeId.set(null);
        this.myEmployeeName.set(null);
      },
    });

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.claimId = id;
        this.load();
      }
    });
  }

  protected isCancellable(status: string): boolean {
    return CANCELLABLE_EXPENSE_CLAIM_STATUSES.includes(status);
  }

  private load(): void {
    this.commentsInput = '';
    this.cancelReasonInput = '';
    this.claimService.getById(this.claimId).subscribe((claim) => this.claim.set(claim));
    this.claimService.listLines(this.claimId).subscribe((lines) => this.lines.set([...lines]));
    this.claimService.listApprovals(this.claimId).subscribe((approvals) => this.approvals.set([...approvals]));
  }

  protected addLine(): void {
    if (this.lineForm.invalid) {
      return;
    }

    const value = this.lineForm.getRawValue();
    this.addingLine.set(true);

    this.claimService.addLine(this.claimId, { ...value, description: value.description || null }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('expenseClaims.toast.lineAdded'));
        this.lineForm.reset({ category: 0, currency: value.currency, description: '' });
        this.addingLine.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('expenseClaims.toast.addLineFailed'));
        this.addingLine.set(false);
      },
    });
  }

  protected removeLine(line: ExpenseClaimLine): void {
    this.claimService.removeLine(line.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('expenseClaims.toast.lineRemoved'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('expenseClaims.toast.removeLineFailed')),
    });
  }

  protected submit(): void {
    this.runLifecycleAction(this.claimService.submit(this.claimId), this.translate.instant('expenseClaims.toast.submitted'));
  }

  protected reimburse(): void {
    this.runLifecycleAction(this.claimService.reimburse(this.claimId), this.translate.instant('expenseClaims.toast.reimbursed'));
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
        this.toastService.error(this.translate.instant('expenseClaims.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected approve(): void {
    const approverId = this.myEmployeeId();

    if (!approverId) {
      return;
    }

    this.actionLoading.set(true);

    this.claimService.approve(this.claimId, approverId, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('expenseClaims.toast.approved'));
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('expenseClaims.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected reject(): void {
    const approverId = this.myEmployeeId();

    if (!approverId || !this.commentsInput) {
      return;
    }

    this.actionLoading.set(true);

    this.claimService.reject(this.claimId, approverId, this.commentsInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('expenseClaims.toast.rejected'));
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('expenseClaims.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected cancel(): void {
    this.cancelLoading.set(true);

    this.claimService.cancel(this.claimId, this.cancelReasonInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('expenseClaims.toast.cancelled'));
        this.cancelLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('expenseClaims.toast.cancelFailed'));
        this.cancelLoading.set(false);
      },
    });
  }
}
