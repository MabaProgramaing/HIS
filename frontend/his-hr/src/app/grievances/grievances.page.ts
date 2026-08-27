import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CONFIDENTIALITY_LEVELS, GRIEVANCE_CATEGORIES, Grievance } from './grievances.models';
import { GrievanceService } from './grievances.service';

@Component({
  selector: 'his-hr-grievances-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, CheckboxModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Grievances</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">File Grievance</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__toggle" for="grievance-is-anonymous">
                <p-checkbox inputId="grievance-is-anonymous" [binary]="true" formControlName="isAnonymous" />
                Anonymous
              </label>

              @if (!form.controls.isAnonymous.value) {
                <label class="master-data-page__field" for="grievance-employee-id">
                  Employee <span aria-hidden="true">*</span>
                  <p-select
                    inputId="grievance-employee-id"
                    formControlName="employeeId"
                    [options]="employeeOptions()"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="Select employee..."
                    [filter]="true"
                    fluid
                  />
                </label>
              }

              <label class="master-data-page__field" for="grievance-against-employee-id">
                Against Employee (optional)
                <p-select
                  inputId="grievance-against-employee-id"
                  formControlName="againstEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="— (none)"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="grievance-category">
                Category
                <p-select
                  inputId="grievance-category"
                  formControlName="category"
                  [options]="categories"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input label="Description" formControlName="description" [required]="true" />
              <gl-input type="date" label="Filed Date" formControlName="filedDate" [required]="true" placeholder="YYYY-MM-DD" />

              <label class="master-data-page__field" for="grievance-confidentiality-level">
                Confidentiality Level
                <p-select
                  inputId="grievance-confidentiality-level"
                  formControlName="confidentialityLevel"
                  [options]="confidentialityLevels"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">File Grievance</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Grievances</h2>

            <p-table [value]="grievances()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Employee</th>
                  <th>Category</th>
                  <th>Filed Date</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-g>
                <tr (click)="open(g)" class="master-data-page__row">
                  <td>{{ g.isAnonymous ? 'Anonymous' : (g.employeeName ?? '—') }}</td>
                  <td>{{ g.category }}</td>
                  <td>{{ g.filedDate }}</td>
                  <td>{{ g.status }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="master-data-page__empty">No grievances yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class GrievancesPage {
  private readonly grievanceService = inject(GrievanceService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly categories = [...GRIEVANCE_CATEGORIES];
  protected readonly confidentialityLevels = [...CONFIDENTIALITY_LEVELS];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly grievances = signal<Grievance[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    isAnonymous: [false],
    employeeId: [null as string | null],
    againstEmployeeId: [null as string | null],
    category: [0],
    description: ['', Validators.required],
    filedDate: ['', Validators.required],
    confidentialityLevel: [1],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadGrievances();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.isAnonymous && !value.employeeId) {
      return;
    }

    this.creating.set(true);

    this.grievanceService
      .create(
        {
          employeeId: value.isAnonymous ? null : value.employeeId,
          isAnonymous: value.isAnonymous,
          againstEmployeeId: value.againstEmployeeId,
          category: value.category,
          description: value.description,
          filedDate: value.filedDate,
          confidentialityLevel: value.confidentialityLevel,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success('Grievance filed.');
          this.creating.set(false);
          this.router.navigate(['/grievances', id]);
        },
        error: () => {
          this.toastService.error('Failed to file grievance.');
          this.creating.set(false);
        },
      });
  }

  protected open(grievance: Grievance): void {
    this.router.navigate(['/grievances', grievance.id]);
  }

  private loadGrievances(): void {
    this.grievanceService.list(null, null, null).subscribe((page) => this.grievances.set([...page.items]));
  }
}
