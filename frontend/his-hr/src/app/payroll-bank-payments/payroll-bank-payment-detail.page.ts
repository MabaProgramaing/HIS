import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PayrollBankBatch, PayrollBankPaymentLine } from './payroll-bank-payments.models';
import { PayrollBankPaymentService } from './payroll-bank-payments.service';

@Component({
  selector: 'his-hr-payroll-bank-payment-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (batch(); as b) {
        <div class="contract-form">
          <h1>{{ b.batchNumber }}</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ b.status }}</strong> &middot; Run: {{ b.payrollRunNumber }}@if (b.bankName) { &middot; {{ b.bankName }} }</span>
            <div class="contract-form__status-actions">
              @if (b.status === 'Generated') {
                <gl-button [loading]="actionLoading()" (pressed)="submitBatch()">Submit</gl-button>
              }
              @if (b.status === 'Submitted') {
                <gl-button [loading]="actionLoading()" (pressed)="reconcileBatch()">Reconcile</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Payment Lines</div>

            @if (lines().length === 0) {
              <p class="privilege-detail__empty">No payment lines yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Amount</th>
                      <th>Bank Account</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (l of lines(); track l.id) {
                      <tr>
                        <td>{{ l.employeeName }}</td>
                        <td>{{ l.amount }}</td>
                        <td>{{ l.bankAccountNumberSnapshot ?? '—' }}</td>
                        <td>{{ l.status }}@if (l.rejectionReason) { — {{ l.rejectionReason }} }</td>
                        <td class="master-data-page__actions-col">
                          @if (l.status === 'Pending') {
                            <gl-button variant="ghost" (pressed)="markPaid(l)">Mark Paid</gl-button>
                            <gl-button variant="ghost" (pressed)="startReject(l)">Reject</gl-button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }

            @if (rejectingLineId()) {
              <div class="eval-page__row">
                <gl-input label="Rejection Reason" [required]="true" [(ngModel)]="rejectReasonInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="eval-page__actions">
                <gl-button variant="danger" [disabled]="!rejectReasonInput" (pressed)="confirmReject()">Confirm Reject</gl-button>
                <gl-button variant="secondary" (pressed)="cancelReject()">Cancel</gl-button>
              </div>
            }
          </section>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class PayrollBankPaymentDetailPage {
  private readonly bankPaymentService = inject(PayrollBankPaymentService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly batch = signal<PayrollBankBatch | null>(null);
  protected readonly lines = signal<PayrollBankPaymentLine[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly rejectingLineId = signal<string | null>(null);

  protected rejectReasonInput = '';

  private batchId!: string;

  constructor() {
    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.batchId = id;
        this.load();
      }
    });
  }

  private load(): void {
    this.rejectingLineId.set(null);
    this.rejectReasonInput = '';
    this.bankPaymentService.listBatches(null).subscribe((batches) => this.batch.set(batches.find((b) => b.id === this.batchId) ?? null));
    this.loadLines();
  }

  private loadLines(): void {
    this.bankPaymentService.listLines(this.batchId).subscribe((lines) => this.lines.set([...lines]));
  }

  protected submitBatch(): void {
    this.runLifecycleAction(this.bankPaymentService.submitBatch(this.batchId), 'Batch submitted.');
  }

  protected reconcileBatch(): void {
    this.runLifecycleAction(this.bankPaymentService.reconcileBatch(this.batchId), 'Batch reconciled.');
  }

  private runLifecycleAction(request$: import('rxjs').Observable<void>, successMessage: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid for this batch right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected markPaid(line: PayrollBankPaymentLine): void {
    this.bankPaymentService.markLinePaid(line.id).subscribe({
      next: () => {
        this.toastService.success('Line marked paid.');
        this.loadLines();
      },
      error: () => this.toastService.error('Failed to mark line paid.'),
    });
  }

  protected startReject(line: PayrollBankPaymentLine): void {
    this.rejectingLineId.set(line.id);
    this.rejectReasonInput = '';
  }

  protected cancelReject(): void {
    this.rejectingLineId.set(null);
  }

  protected confirmReject(): void {
    const lineId = this.rejectingLineId();

    if (!lineId || !this.rejectReasonInput) {
      return;
    }

    this.bankPaymentService.rejectLine(lineId, this.rejectReasonInput).subscribe({
      next: () => {
        this.toastService.success('Line rejected.');
        this.rejectingLineId.set(null);
        this.loadLines();
      },
      error: () => this.toastService.error('Failed to reject line.'),
    });
  }
}
