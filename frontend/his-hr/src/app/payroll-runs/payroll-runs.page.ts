import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { PAYROLL_RUN_TYPES, PayrollRun } from './payroll-runs.models';
import { PayrollRunService } from './payroll-runs.service';

@Component({
  selector: 'his-hr-payroll-runs-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Payroll Runs</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Payroll Run</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <gl-input label="Payroll Run Number" formControlName="payrollRunNumber" [required]="true" placeholder="e.g. PR-2026-08" />

              <label class="master-data-page__field">
                Facility (blank = all facilities)
                <select class="master-data-page__select" formControlName="facilityId">
                  <option [ngValue]="null">All facilities</option>
                  @for (f of facilities(); track f.id) {
                    <option [ngValue]="f.id">{{ f.name }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                Run Type <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="runType">
                  @for (t of runTypes; track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>

              <div class="eval-page__row">
                <gl-input label="Pay Period Start" type="date" placeholder="YYYY-MM-DD" formControlName="payPeriodStart" [required]="true" />
                <gl-input label="Pay Period End" type="date" placeholder="YYYY-MM-DD" formControlName="payPeriodEnd" [required]="true" />
              </div>

              <label class="master-data-page__field">
                Adjusts Payroll Run (optional)
                <select class="master-data-page__select" formControlName="adjustsPayrollRunId">
                  <option [ngValue]="null">None</option>
                  @for (r of runs(); track r.id) {
                    <option [ngValue]="r.id">{{ r.payrollRunNumber }}</option>
                  }
                </select>
              </label>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Run</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Runs</h2>

            @if (runs().length === 0) {
              <p class="master-data-page__empty">No payroll runs yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Run Number</th>
                      <th>Facility</th>
                      <th>Type</th>
                      <th>Period</th>
                      <th>Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (r of runs(); track r.id) {
                      <tr (click)="open(r)" class="master-data-page__row">
                        <td class="master-data-page__code">{{ r.payrollRunNumber }}</td>
                        <td>{{ r.facilityName ?? 'All facilities' }}</td>
                        <td>{{ r.runType }}</td>
                        <td>{{ r.payPeriodStart }} – {{ r.payPeriodEnd }}</td>
                        <td>{{ r.status }}</td>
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
export class PayrollRunsPage {
  private readonly runService = inject(PayrollRunService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly runTypes = PAYROLL_RUN_TYPES;
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly runs = signal<PayrollRun[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    payrollRunNumber: ['', Validators.required],
    facilityId: [null as string | null],
    runType: [1, Validators.required],
    payPeriodStart: ['', Validators.required],
    payPeriodEnd: ['', Validators.required],
    adjustsPayrollRunId: [null as string | null],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadRuns();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.runService.create(value, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.toastService.success('Payroll run created.');
        this.creating.set(false);
        this.router.navigate(['/payroll-runs', result.id]);
      },
      error: () => {
        this.toastService.error('Failed to create payroll run.');
        this.creating.set(false);
      },
    });
  }

  protected open(run: PayrollRun): void {
    this.router.navigate(['/payroll-runs', run.id]);
  }

  private loadRuns(): void {
    this.runService.list(null, null).subscribe((runs) => this.runs.set([...runs]));
  }
}
