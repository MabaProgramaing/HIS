import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CANCELLABLE_EXPENSE_CLAIM_STATUSES, EXPENSE_CATEGORIES, ExpenseClaim, ExpenseClaimApproval, ExpenseClaimLine } from './expense-claims.models';
import { ExpenseClaimService } from './expense-claims.service';

@Component({
  selector: 'his-hr-expense-claim-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (claim(); as c) {
        <div class="contract-form">
          <h1>{{ c.claimNumber }} — {{ c.employeeName }}</h1>

          <div class="contract-form__status-bar">
            <span>
              Status: <strong>{{ c.status }}</strong>
              @if (c.currentStage) { &middot; Awaiting: {{ c.currentStage }} }
              &middot; Reimbursement: {{ c.reimbursementStatus }}
            </span>
            <div class="contract-form__status-actions">
              @if (c.status === 'Draft') {
                <gl-button [disabled]="lines().length === 0" [loading]="actionLoading()" (pressed)="submit()">Submit</gl-button>
              }
              @if (c.status === 'Approved') {
                <gl-button [loading]="actionLoading()" (pressed)="reimburse()">Mark Reimbursed</gl-button>
              }
              @if (isCancellable(c.status)) {
                <gl-button variant="danger" [loading]="cancelLoading()" (pressed)="cancel()">Cancel Claim</gl-button>
              }
            </div>
          </div>

          @if (c.status === 'Pending') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Decision ({{ c.currentStage }})</div>
              <div class="contract-form__row">
                <label class="contract-form__field" for="claim-approver">
                  Approving As <span aria-hidden="true">*</span>
                  <p-select
                    inputId="claim-approver"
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

          @if (isCancellable(c.status)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Cancel Reason</div>
              <gl-input label="Reason" [(ngModel)]="cancelReasonInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Currency: {{ c.currency }}</p>
            <p>Total Amount: {{ c.totalAmount }}</p>
            @if (c.costCenterName) { <p>Cost Center: {{ c.costCenterName }}</p> }
            @if (c.reimbursedAt) { <p>Reimbursed at: {{ c.reimbursedAt.substring(0, 10) }}</p> }
            @if (c.rejectionReason) { <p>Rejection reason: {{ c.rejectionReason }}</p> }
            @if (c.cancellationReason) { <p>Cancellation reason: {{ c.cancellationReason }}</p> }
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Lines</div>

            <p-table [value]="lines()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Category</th>
                  <th>Amount</th>
                  <th>Currency</th>
                  <th>Description</th>
                  @if (c.status === 'Draft') { <th class="master-data-page__actions-col">Actions</th> }
                </tr>
              </ng-template>
              <ng-template #body let-l>
                <tr>
                  <td>{{ l.category }}</td>
                  <td>{{ l.amount }}</td>
                  <td>{{ l.currency }}</td>
                  <td>{{ l.description ?? '—' }}</td>
                  @if (c.status === 'Draft') {
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="removeLine(l)">Remove</gl-button>
                    </td>
                  }
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="privilege-detail__empty">No expense lines yet.</td></tr>
              </ng-template>
            </p-table>

            @if (c.status === 'Draft') {
              <form [formGroup]="lineForm" (ngSubmit)="addLine()" class="master-data-page__form">
                <div class="contract-form__section-title">Add Line</div>
                <label class="master-data-page__field" for="claim-line-category">
                  Category
                  <p-select
                    inputId="claim-line-category"
                    formControlName="category"
                    [options]="categories"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <div class="eval-page__row">
                  <gl-input label="Amount" type="number" formControlName="amount" [required]="true" />
                  <gl-input label="Currency" formControlName="currency" [required]="true" placeholder="e.g. USD" />
                </div>
                <gl-input label="Description" formControlName="description" placeholder="optional" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingLine()" [disabled]="lineForm.invalid" (pressed)="addLine()">Add Line</gl-button>
                </div>
              </form>
            }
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
export class ExpenseClaimDetailPage {
  private readonly claimService = inject(ExpenseClaimService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly categories = [...EXPENSE_CATEGORIES];
  protected readonly claim = signal<ExpenseClaim | null>(null);
  protected readonly lines = signal<ExpenseClaimLine[]>([]);
  protected readonly approvals = signal<ExpenseClaimApproval[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly cancelLoading = signal(false);
  protected readonly addingLine = signal(false);

  protected approverIdInput: string | null = null;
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
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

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
    this.approverIdInput = null;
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
        this.toastService.success('Line added.');
        this.lineForm.reset({ category: 0, currency: value.currency, description: '' });
        this.addingLine.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to add line.');
        this.addingLine.set(false);
      },
    });
  }

  protected removeLine(line: ExpenseClaimLine): void {
    this.claimService.removeLine(line.id).subscribe({
      next: () => {
        this.toastService.success('Line removed.');
        this.load();
      },
      error: () => this.toastService.error('Failed to remove line.'),
    });
  }

  protected submit(): void {
    this.runLifecycleAction(this.claimService.submit(this.claimId), 'Expense claim submitted.');
  }

  protected reimburse(): void {
    this.runLifecycleAction(this.claimService.reimburse(this.claimId), 'Expense claim marked as reimbursed.');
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

    this.claimService.approve(this.claimId, this.approverIdInput, this.commentsInput || null).subscribe({
      next: () => {
        this.toastService.success('Expense claim approved.');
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

    this.claimService.reject(this.claimId, this.approverIdInput, this.commentsInput).subscribe({
      next: () => {
        this.toastService.success('Expense claim rejected.');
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

    this.claimService.cancel(this.claimId, this.cancelReasonInput || null).subscribe({
      next: () => {
        this.toastService.success('Expense claim cancelled.');
        this.cancelLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('This claim can no longer be cancelled.');
        this.cancelLoading.set(false);
      },
    });
  }
}
