import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PayrollRun } from '../payroll-runs/payroll-runs.models';
import { PayrollRunService } from '../payroll-runs/payroll-runs.service';
import { PayrollBankBatch } from './payroll-bank-payments.models';
import { PayrollBankPaymentService } from './payroll-bank-payments.service';

@Component({
  selector: 'his-hr-payroll-bank-payments-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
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
              <label class="master-data-page__field">
                Payroll Run (Locked) <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="payrollRunId">
                  <option [ngValue]="null">Select payroll run...</option>
                  @for (r of lockedRuns(); track r.id) {
                    <option [ngValue]="r.id">{{ r.payrollRunNumber }}</option>
                  }
                </select>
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

            @if (batches().length === 0) {
              <p class="master-data-page__empty">No bank batches yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Batch Number</th>
                      <th>Payroll Run</th>
                      <th>Bank</th>
                      <th>Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (b of batches(); track b.id) {
                      <tr (click)="open(b)" class="master-data-page__row">
                        <td class="master-data-page__code">{{ b.batchNumber }}</td>
                        <td>{{ b.payrollRunNumber }}</td>
                        <td>{{ b.bankName ?? '—' }}</td>
                        <td>{{ b.status }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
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
