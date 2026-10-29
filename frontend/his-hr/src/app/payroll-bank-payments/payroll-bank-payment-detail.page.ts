import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent,
  SkeletonComponent, statusBadgeTone, ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PAYROLL_BANK_BATCH_STATUSES, PAYROLL_BANK_PAYMENT_LINE_STATUSES, PayrollBankBatch, PayrollBankPaymentLine } from './payroll-bank-payments.models';
import { PayrollBankPaymentService } from './payroll-bank-payments.service';

@Component({
  selector: 'his-hr-payroll-bank-payment-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, FormsModule,
    DataTableCellDirective, DataTableComponent, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (batch(); as b) {
        <div class="contract-form">
          <h1>{{ b.batchNumber }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(b.status)">{{ batchStatusLabels()[b.status] ?? b.status }}</span> &middot;
              {{ 'payrollBankPayments.detail.runLabel' | translate }} {{ b.payrollRunNumber }}@if (b.bankName) { &middot; {{ b.bankName }} }
            </span>
            <div class="contract-form__status-actions">
              @if (b.status === 'Generated') {
                <gl-button [loading]="actionLoading()" (pressed)="submitBatch()">{{ 'payrollBankPayments.detail.submit' | translate }}</gl-button>
              }
              @if (b.status === 'Submitted') {
                <gl-button [loading]="actionLoading()" (pressed)="reconcileBatch()">{{ 'payrollBankPayments.detail.reconcile' | translate }}</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <gl-data-table
              [items]="lines()"
              [columns]="lineColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'payrollBankPayments.detail.paymentLines' | translate"
              [rowActions]="lineRowActions()"
            >
              <ng-template glCell="status" let-l>
                <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(l.status)">{{ lineStatusLabels()[l.status] ?? l.status }}</span>
                @if (l.rejectionReason) { — {{ l.rejectionReason }} }
              </ng-template>
            </gl-data-table>

            @if (rejectingLineId()) {
              <div class="eval-page__row">
                <gl-input [multiline]="true" [label]="'payrollBankPayments.detail.rejectionReason' | translate" [required]="true" [(ngModel)]="rejectReasonInput" [ngModelOptions]="{ standalone: true }" />
              </div>
              <div class="eval-page__actions">
                <gl-button variant="danger" [disabled]="!rejectReasonInput" (pressed)="confirmReject()">{{ 'payrollBankPayments.detail.confirmReject' | translate }}</gl-button>
                <gl-button variant="secondary" (pressed)="cancelReject()">{{ 'common.cancel' | translate }}</gl-button>
              </div>
            }
          </section>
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
export class PayrollBankPaymentDetailPage {
  private readonly bankPaymentService = inject(PayrollBankPaymentService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly batch = signal<PayrollBankBatch | null>(null);
  protected readonly lines = signal<PayrollBankPaymentLine[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly rejectingLineId = signal<string | null>(null);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly batchStatusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(
      PAYROLL_BANK_BATCH_STATUSES.map((s) => [s.name, this.translate.instant(`payrollBankPayments.batchStatuses.${s.translationKey}`)]),
    ) as Partial<Record<string, string>>;
  });

  protected readonly lineStatusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(
      PAYROLL_BANK_PAYMENT_LINE_STATUSES.map((s) => [s.name, this.translate.instant(`payrollBankPayments.lineStatuses.${s.translationKey}`)]),
    ) as Partial<Record<string, string>>;
  });

  protected readonly lineColumns = computed<DataTableColumn<PayrollBankPaymentLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('payrollBankPayments.detail.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'amount', header: this.translate.instant('payrollBankPayments.detail.amount'), cell: (row) => String(row.amount) },
      { key: 'bankAccount', header: this.translate.instant('payrollBankPayments.detail.bankAccount'), cell: (row) => row.bankAccountNumberSnapshot ?? '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly lineRowActions = computed<DataTableRowAction<PayrollBankPaymentLine>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-check',
        label: this.translate.instant('payrollBankPayments.detail.markPaid'),
        visible: (row) => row.status === 'Pending',
        onClick: (row) => this.markPaid(row),
      },
      {
        icon: 'pi pi-times',
        label: this.translate.instant('payrollBankPayments.detail.reject'),
        severity: 'danger',
        visible: (row) => row.status === 'Pending',
        onClick: (row) => this.startReject(row),
      },
    ];
  });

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
    this.runLifecycleAction(this.bankPaymentService.submitBatch(this.batchId), this.translate.instant('payrollBankPayments.toast.batchSubmitted'));
  }

  protected reconcileBatch(): void {
    this.runLifecycleAction(this.bankPaymentService.reconcileBatch(this.batchId), this.translate.instant('payrollBankPayments.toast.batchReconciled'));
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
        this.toastService.error(this.translate.instant('payrollBankPayments.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected markPaid(line: PayrollBankPaymentLine): void {
    this.bankPaymentService.markLinePaid(line.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('payrollBankPayments.toast.linePaid'));
        this.loadLines();
      },
      error: () => this.toastService.error(this.translate.instant('payrollBankPayments.toast.linePaidFailed')),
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
        this.toastService.success(this.translate.instant('payrollBankPayments.toast.lineRejected'));
        this.rejectingLineId.set(null);
        this.loadLines();
      },
      error: () => this.toastService.error(this.translate.instant('payrollBankPayments.toast.lineRejectFailed')),
    });
  }
}
