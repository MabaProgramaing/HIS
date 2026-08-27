import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { DEPENDENT_RELATIONSHIPS, EmployeeDependent } from './employee-dependents.models';
import { EmployeeDependentService } from './employee-dependents.service';

@Component({
  selector: 'his-hr-employee-dependents-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, TableModule, TagModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Employee Dependents</h1>

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">Employee</h2>
          <label class="master-data-page__field" for="dependent-employee">
            Employee
            <p-select
              inputId="dependent-employee"
              [(ngModel)]="selectedEmployeeIdInput"
              [ngModelOptions]="{ standalone: true }"
              (ngModelChange)="onEmployeeChange()"
              [options]="employeeOptions()"
              optionLabel="label"
              optionValue="value"
              placeholder="Select employee..."
              [showClear]="true"
              [filter]="true"
              fluid
            />
          </label>
        </section>

        @if (selectedEmployeeIdInput) {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Dependent</h2>

              <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
                <gl-input label="Full Name" formControlName="fullName" [required]="true" />
                <label class="master-data-page__field" for="dependent-relationship">
                  Relationship
                  <p-select
                    inputId="dependent-relationship"
                    formControlName="relationship"
                    [options]="relationships"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <gl-input label="Date of Birth" type="date" placeholder="YYYY-MM-DD" formControlName="dateOfBirth" />
                <gl-input label="National ID" formControlName="nationalId" placeholder="optional" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Add Dependent</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Dependents</h2>
              <p-table [value]="dependents()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Name</th>
                    <th>Relationship</th>
                    <th>Date of Birth</th>
                    <th>National ID</th>
                    <th>Status</th>
                    <th class="master-data-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-d>
                  <tr>
                    <td>{{ d.fullName }}</td>
                    <td>{{ d.relationship }}</td>
                    <td>{{ d.dateOfBirth ?? '—' }}</td>
                    <td>{{ d.nationalId ?? '—' }}</td>
                    <td><p-tag [severity]="d.isActive ? 'success' : 'secondary'" [value]="d.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleActive(d)">{{ d.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="6" class="master-data-page__empty">No dependents for this employee yet.</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class EmployeeDependentsPage {
  private readonly dependentService = inject(EmployeeDependentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly relationships = [...DEPENDENT_RELATIONSHIPS];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly dependents = signal<EmployeeDependent[]>([]);
  protected readonly creating = signal(false);

  protected selectedEmployeeIdInput: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    fullName: ['', Validators.required],
    relationship: [0],
    dateOfBirth: [''],
    nationalId: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
  }

  protected onEmployeeChange(): void {
    this.dependents.set([]);
    this.loadDependents();
  }

  private loadDependents(): void {
    if (this.selectedEmployeeIdInput) {
      this.dependentService.list(this.selectedEmployeeIdInput).subscribe((dependents) => this.dependents.set([...dependents]));
    }
  }

  protected create(): void {
    if (this.form.invalid || !this.selectedEmployeeIdInput) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.dependentService
      .create(
        {
          employeeId: this.selectedEmployeeIdInput,
          fullName: value.fullName,
          relationship: value.relationship,
          dateOfBirth: value.dateOfBirth || null,
          nationalId: value.nationalId || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Dependent added.');
          this.form.reset({ relationship: 0, dateOfBirth: '', nationalId: '' });
          this.creating.set(false);
          this.loadDependents();
        },
        error: () => {
          this.toastService.error('Failed to add dependent.');
          this.creating.set(false);
        },
      });
  }

  protected toggleActive(dependent: EmployeeDependent): void {
    const nextActive = !dependent.isActive;

    this.dependentService.setActive(dependent.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Dependent activated.' : 'Dependent deactivated.');
        this.loadDependents();
      },
      error: () => this.toastService.error('Failed to update dependent status.'),
    });
  }
}
