import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { COMPENSATION_CHANGE_TYPES, CompensationChangeRequest } from './compensation-requests.models';
import { CompensationRequestService } from './compensation-requests.service';

@Component({
  selector: 'his-hr-compensation-requests-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Compensation Requests</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Compensation Request</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="compensation-employee">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="compensation-employee"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="compensation-change-type">
                Change Type
                <p-select
                  inputId="compensation-change-type"
                  formControlName="changeType"
                  [options]="changeTypes"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input label="Proposed Salary" type="number" formControlName="proposedSalary" [required]="true" />
              <gl-input label="Effective Date" type="date" placeholder="YYYY-MM-DD" formControlName="effectiveDate" [required]="true" />
              <gl-input label="Justification" formControlName="justification" placeholder="optional" />

              <div class="eval-page__row">
                <gl-input label="Performance Score" type="number" formControlName="performanceScore" placeholder="optional" />
                <gl-input label="Department Budget Amount" type="number" formControlName="departmentBudgetAmount" placeholder="optional" />
              </div>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Request</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Requests</h2>

            <p-table [value]="requests()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Employee</th>
                  <th>Type</th>
                  <th>Current</th>
                  <th>Proposed</th>
                  <th>Effective</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-r>
                <tr (click)="open(r)" class="master-data-page__row">
                  <td>{{ r.employeeName }}</td>
                  <td>{{ r.changeType }}</td>
                  <td>{{ r.currentSalary }}</td>
                  <td>{{ r.proposedSalary }}</td>
                  <td>{{ r.effectiveDate }}</td>
                  <td>{{ r.status }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="6" class="master-data-page__empty">No compensation requests yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class CompensationRequestsPage {
  private readonly requestService = inject(CompensationRequestService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly changeTypes = [...COMPENSATION_CHANGE_TYPES];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly requests = signal<CompensationChangeRequest[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    changeType: [0],
    proposedSalary: [0, Validators.required],
    effectiveDate: ['', Validators.required],
    justification: [''],
    performanceScore: [null as number | null],
    departmentBudgetAmount: [null as number | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadRequests();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.creating.set(true);

    this.requestService
      .create(
        {
          employeeId: value.employeeId,
          changeType: value.changeType,
          proposedSalary: value.proposedSalary,
          effectiveDate: value.effectiveDate,
          justification: value.justification || null,
          performanceScore: value.performanceScore,
          departmentBudgetAmount: value.departmentBudgetAmount,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success('Compensation request created.');
          this.creating.set(false);
          this.router.navigate(['/compensation-requests', id]);
        },
        error: () => {
          this.toastService.error('Failed to create compensation request.');
          this.creating.set(false);
        },
      });
  }

  protected open(request: CompensationChangeRequest): void {
    this.router.navigate(['/compensation-requests', request.id]);
  }

  private loadRequests(): void {
    this.requestService.list(null, null).subscribe((page) => this.requests.set([...page.items]));
  }
}
