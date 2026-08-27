import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { DISCIPLINARY_SEVERITIES, DisciplinaryCase } from './disciplinary-cases.models';
import { DisciplinaryCaseService } from './disciplinary-cases.service';

@Component({
  selector: 'his-hr-disciplinary-cases-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Disciplinary Cases</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Report Case</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="disciplinary-employee-id">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="disciplinary-employee-id"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>

              <gl-input label="Reported By" formControlName="reportedBy" [required]="true" />
              <gl-input type="date" label="Incident Date" formControlName="incidentDate" [required]="true" placeholder="YYYY-MM-DD" />
              <gl-input label="Description" formControlName="description" [required]="true" />

              <label class="master-data-page__field" for="disciplinary-severity">
                Severity
                <p-select
                  inputId="disciplinary-severity"
                  formControlName="severity"
                  [options]="severities"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Report Case</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Cases</h2>

            <p-table [value]="cases()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Employee</th>
                  <th>Incident Date</th>
                  <th>Severity</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-c>
                <tr (click)="open(c)" class="master-data-page__row">
                  <td>{{ c.employeeName }}</td>
                  <td>{{ c.incidentDate }}</td>
                  <td>{{ c.severity }}</td>
                  <td>{{ c.status }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="master-data-page__empty">No disciplinary cases yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class DisciplinaryCasesPage {
  private readonly caseService = inject(DisciplinaryCaseService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly severities = [...DISCIPLINARY_SEVERITIES];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly cases = signal<DisciplinaryCase[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    reportedBy: ['', Validators.required],
    incidentDate: ['', Validators.required],
    description: ['', Validators.required],
    severity: [0],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadCases();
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

    this.caseService
      .create(
        {
          employeeId: value.employeeId,
          reportedBy: value.reportedBy,
          incidentDate: value.incidentDate,
          description: value.description,
          severity: value.severity,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success('Disciplinary case reported.');
          this.creating.set(false);
          this.router.navigate(['/disciplinary-cases', id]);
        },
        error: () => {
          this.toastService.error('Failed to report disciplinary case.');
          this.creating.set(false);
        },
      });
  }

  protected open(disciplinaryCase: DisciplinaryCase): void {
    this.router.navigate(['/disciplinary-cases', disciplinaryCase.id]);
  }

  private loadCases(): void {
    this.caseService.list(null, null).subscribe((page) => this.cases.set([...page.items]));
  }
}
