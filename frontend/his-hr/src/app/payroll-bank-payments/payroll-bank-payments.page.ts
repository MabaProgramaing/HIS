import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PayrollRun } from '../payroll-runs/payroll-runs.models';
import { PayrollRunService } from '../payroll-runs/payroll-runs.service';
import { PAYROLL_BANK_BATCH_STATUSES, PayrollBankBatch } from './payroll-bank-payments.models';
import { PayrollBankPaymentService } from './payroll-bank-payments.service';

@Component({
  selector: 'his-hr-payroll-bank-payments-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, DataTableCellDirective, DataTableComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'payrollBankPayments.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'payrollBankPayments.list.generateBatch' | translate }}</h2>

            <form (ngSubmit)="generate()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="generating()" [disabled]="!formState.valid()" (pressed)="generate()">{{ 'payrollBankPayments.list.generateBatch' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="batches()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'payrollBankPayments.list.batches' | translate"
              (rowClick)="open($event)"
            >
              <ng-template glCell="status" let-b>
                <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(b.status)">{{ batchStatusLabels()[b.status] ?? b.status }}</span>
              </ng-template>
            </gl-data-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class PayrollBankPaymentsPage {
  private readonly bankPaymentService = inject(PayrollBankPaymentService);
  private readonly runService = inject(PayrollRunService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly lockedRuns = signal<PayrollRun[]>([]);
  protected readonly lockedRunFieldOptions = computed<readonly FieldOption[]>(() => this.lockedRuns().map((r) => ({ id: r.id, label: r.payrollRunNumber })));
  protected readonly batches = signal<PayrollBankBatch[]>([]);
  protected readonly generating = signal(false);

  protected readonly columns = computed<DataTableColumn<PayrollBankBatch>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'batchNumber', header: this.translate.instant('payrollBankPayments.list.batchNumber'), alwaysVisible: true, cell: (row) => row.batchNumber },
      { key: 'payrollRun', header: this.translate.instant('payrollBankPayments.list.payrollRun'), cell: (row) => row.payrollRunNumber },
      { key: 'bank', header: this.translate.instant('payrollBankPayments.list.bank'), cell: (row) => row.bankName ?? '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly batchStatusLabels = computed(() => {
    this.translate.currentLang();
    return Object.fromEntries(
      PAYROLL_BANK_BATCH_STATUSES.map((s) => [s.name, this.translate.instant(`payrollBankPayments.batchStatuses.${s.translationKey}`)]),
    ) as Partial<Record<string, string>>;
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'payrollRunId', fieldType: 'select', required: true },
    { key: 'batchNumber', fieldType: 'text', required: true },
    { key: 'bankName', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup({ id: 'payroll-bank-payment', fields: PayrollBankPaymentsPage.FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'payroll-bank-payment',
      fields: [
        { ...PayrollBankPaymentsPage.FIELDS[0], label: this.translate.instant('payrollBankPayments.list.payrollRunLocked'), props: { options: this.lockedRunFieldOptions(), placeholder: this.translate.instant('payrollBankPayments.list.selectPayrollRun') } },
        { ...PayrollBankPaymentsPage.FIELDS[1], label: this.translate.instant('payrollBankPayments.list.batchNumber'), props: { placeholder: 'e.g. BATCH-2026-08' } },
        { ...PayrollBankPaymentsPage.FIELDS[2], label: this.translate.instant('payrollBankPayments.list.bankName'), props: { placeholder: 'optional' } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.runService.list(null, 'Locked').subscribe((runs) => this.lockedRuns.set([...runs]));
    this.loadBatches();
  }

  protected generate(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.payrollRunId) {
      return;
    }

    this.generating.set(true);

    this.bankPaymentService
      .generateBatch({ payrollRunId: value.payrollRunId, batchNumber: value.batchNumber, bankName: value.bankName || null }, crypto.randomUUID())
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('payrollBankPayments.toast.batchGenerated'));
          this.generating.set(false);
          this.router.navigate(['/payroll-bank-payments', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('payrollBankPayments.toast.batchGenerateFailed'));
          this.generating.set(false);
        },
      });
  }

  protected open(batch: PayrollBankBatch): void {
    this.router.navigate(['/payroll-bank-payments', batch.id]);
  }

  private loadBatches(): void {
    this.bankPaymentService.listBatches(null).subscribe((batches) => this.batches.set([...batches]));
  }
}
