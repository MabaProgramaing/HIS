import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PayrollRun } from '../payroll-runs/payroll-runs.models';
import { PayrollRunService } from '../payroll-runs/payroll-runs.service';
import { PayrollBankBatch } from './payroll-bank-payments.models';
import { PayrollBankPaymentService } from './payroll-bank-payments.service';

@Component({
  selector: 'his-hr-payroll-bank-payments-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Bank Payments</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Generate Batch</h2>

            <form [formGroup]="form" (ngSubmit)="generate()" class="master-data-page__form">
              <label class="master-data-page__field" for="bank-payment-run">
                Payroll Run (Locked) <span aria-hidden="true">*</span>
                <p-select
                  inputId="bank-payment-run"
                  formControlName="payrollRunId"
                  [options]="lockedRuns()"
                  optionLabel="payrollRunNumber"
                  optionValue="id"
                  placeholder="Select payroll run..."
                  fluid
                />
              </label>
              <gl-input label="Batch Number" formControlName="batchNumber" [required]="true" placeholder="e.g. BATCH-2026-08" />
              <gl-input label="Bank Name" formControlName="bankName" placeholder="optional" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="generating()" [disabled]="form.invalid" (pressed)="generate()">Generate Batch</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Batches</h2>

            <p-table [value]="batches()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Batch Number</th>
                  <th>Payroll Run</th>
                  <th>Bank</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-b>
                <tr (click)="open(b)" class="master-data-page__row">
                  <td class="master-data-page__code">{{ b.batchNumber }}</td>
                  <td>{{ b.payrollRunNumber }}</td>
                  <td>{{ b.bankName ?? '—' }}</td>
                  <td>{{ b.status }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="master-data-page__empty">No bank batches yet.</td></tr>
              </ng-template>
            </p-table>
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
  private readonly formBuilder = inject(FormBuilder);

  protected readonly lockedRuns = signal<PayrollRun[]>([]);
  protected readonly batches = signal<PayrollBankBatch[]>([]);
  protected readonly generating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    payrollRunId: [null as string | null, Validators.required],
    batchNumber: ['', Validators.required],
    bankName: [''],
  });

  constructor() {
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
          this.toastService.success('Bank batch generated.');
          this.generating.set(false);
          this.router.navigate(['/payroll-bank-payments', id]);
        },
        error: () => {
          this.toastService.error('Failed to generate bank batch.');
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
