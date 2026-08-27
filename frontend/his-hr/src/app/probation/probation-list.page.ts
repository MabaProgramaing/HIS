import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Contract } from '../contracts/contract.models';
import { ContractService } from '../contracts/contract.service';
import { ProbationRecordSummary } from './probation.models';
import { ProbationService } from './probation.service';

@Component({
  selector: 'his-hr-probation-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="probation-page">
        <h1>Probation Management</h1>

        <div class="probation-page__grid">
          <section class="probation-page__card">
            <h2 class="probation-page__card-title">Start Probation</h2>

            <form [formGroup]="startForm" (ngSubmit)="startProbation()" class="probation-page__form">
              <label class="probation-page__field">
                Employee <span class="probation-page__required" aria-hidden="true">*</span>
                <select class="probation-page__select" formControlName="employeeId">
                  <option [ngValue]="null">Select employee...</option>
                  @for (employee of employees(); track employee.id) {
                    <option [ngValue]="employee.id">{{ employee.fullName }} ({{ employee.employeeNumber }})</option>
                  }
                </select>
              </label>

              <label class="probation-page__field">
                Contract (optional)
                <select class="probation-page__select" formControlName="contractId">
                  <option [ngValue]="null">— (none)</option>
                  @for (contract of contracts(); track contract.id) {
                    <option [ngValue]="contract.id">{{ contract.contractNumber }}</option>
                  }
                </select>
              </label>

              <gl-input label="Start Date" type="date" placeholder="YYYY-MM-DD" formControlName="startDate" [required]="true" />
              <gl-input label="Period (months)" type="number" formControlName="periodMonths" [required]="true" />

              <div class="probation-page__form-actions">
                <gl-button [loading]="starting()" [disabled]="startForm.invalid" (pressed)="startProbation()">Start Probation</gl-button>
              </div>
            </form>
          </section>

          <section class="probation-page__card">
            <div class="probation-page__card-header">
              <h2 class="probation-page__card-title">Probation Records</h2>
              <label class="probation-page__toggle">
                <input type="checkbox" [checked]="openOnly()" (change)="toggleOpenOnly()" />
                Open only
              </label>
            </div>

            @if (records().length === 0) {
              <p class="probation-page__empty">No probation records found.</p>
            } @else {
              <div class="probation-page__table-wrap">
                <table class="probation-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Start</th>
                      <th>Current End</th>
                      <th>Extensions</th>
                      <th>Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (record of records(); track record.id) {
                      <tr (click)="openRecord(record)" class="probation-page__row">
                        <td class="probation-page__code">{{ record.employeeName }} ({{ record.employeeNumber }})</td>
                        <td>{{ record.startDate }}</td>
                        <td>{{ record.currentEndDate }}</td>
                        <td>{{ record.extensionCount }}</td>
                        <td>
                          <span class="probation-page__status" [attr.data-status]="record.status">{{ record.status }}</span>
                        </td>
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
  styleUrl: './probation-list.page.scss',
})
export class ProbationListPage {
  private readonly probationService = inject(ProbationService);
  private readonly employeeService = inject(EmployeeService);
  private readonly contractService = inject(ContractService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly contracts = signal<Contract[]>([]);
  protected readonly records = signal<ProbationRecordSummary[]>([]);
  protected readonly starting = signal(false);
  protected readonly openOnly = signal(true);

  protected readonly startForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    contractId: [null as string | null],
    startDate: ['', Validators.required],
    periodMonths: [3, [Validators.required, Validators.min(1)]],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.contractService.list(null, null, null, 1, 200).subscribe((page) => this.contracts.set([...page.items]));
    this.load();
  }

  protected toggleOpenOnly(): void {
    this.openOnly.update((value) => !value);
    this.load();
  }

  protected openRecord(record: ProbationRecordSummary): void {
    this.router.navigate(['/probation', record.id]);
  }

  protected startProbation(): void {
    if (this.startForm.invalid) {
      return;
    }

    const value = this.startForm.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.starting.set(true);

    this.probationService.start(value.employeeId, value.contractId, value.startDate, value.periodMonths, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.toastService.success('Probation started.');
        this.starting.set(false);
        this.startForm.reset({ periodMonths: 3 });
        this.router.navigate(['/probation', result.id]);
      },
      error: () => {
        this.toastService.error('Failed to start probation. This employee may already have an open probation record.');
        this.starting.set(false);
      },
    });
  }

  private load(): void {
    this.probationService.list(null, null, this.openOnly(), 1, 200).subscribe((page) => this.records.set([...page.items]));
  }
}
