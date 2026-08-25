import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { RISK_LEVELS, SuccessionPlan } from './succession-plans.models';
import { SuccessionPlanService } from './succession-plans.service';

@Component({
  selector: 'his-hr-succession-plans-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, TagModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Succession Plans</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Succession Plan</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="succession-position-id">
                Position <span aria-hidden="true">*</span>
                <p-select
                  inputId="succession-position-id"
                  formControlName="positionId"
                  [options]="positionOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select position..."
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="succession-current-holder-employee-id">
                Current Holder (optional)
                <p-select
                  inputId="succession-current-holder-employee-id"
                  formControlName="currentHolderEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="— (vacant)"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="succession-risk-of-vacancy">
                Risk of Vacancy
                <p-select
                  inputId="succession-risk-of-vacancy"
                  formControlName="riskOfVacancy"
                  [options]="riskLevels"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <gl-input label="Notes" formControlName="notes" placeholder="optional" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Plan</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Plans</h2>

            <p-table [value]="plans()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Position</th>
                  <th>Current Holder</th>
                  <th>Risk</th>
                  <th>Status</th>
                </tr>
              </ng-template>
              <ng-template #body let-p>
                <tr (click)="open(p)" class="master-data-page__row">
                  <td>{{ p.positionCode }}</td>
                  <td>{{ p.currentHolderName ?? 'Vacant' }}</td>
                  <td>{{ p.riskOfVacancy }}</td>
                  <td><p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="p.isActive ? 'Active' : 'Inactive'" /></td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="4" class="master-data-page__empty">No succession plans yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class SuccessionPlansPage {
  private readonly planService = inject(SuccessionPlanService);
  private readonly employeeService = inject(EmployeeService);
  private readonly positionService = inject(PositionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly riskLevels = [...RISK_LEVELS];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly positions = signal<Position[]>([]);
  protected readonly positionOptions = computed(() => this.positions().map((x) => ({ label: `${x.code} — ${x.jobName}`, value: x.id })));
  protected readonly plans = signal<SuccessionPlan[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    positionId: [null as string | null, Validators.required],
    currentHolderEmployeeId: [null as string | null],
    riskOfVacancy: [1],
    notes: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.positionService.list(null, null, null, null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    this.loadPlans();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.positionId) {
      return;
    }

    this.creating.set(true);

    this.planService
      .create(
        { positionId: value.positionId, currentHolderEmployeeId: value.currentHolderEmployeeId, riskOfVacancy: value.riskOfVacancy, notes: value.notes || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success('Succession plan created.');
          this.creating.set(false);
          this.router.navigate(['/succession-plans', id]);
        },
        error: () => {
          this.toastService.error('Failed to create succession plan. A plan may already exist for that position.');
          this.creating.set(false);
        },
      });
  }

  protected open(plan: SuccessionPlan): void {
    this.router.navigate(['/succession-plans', plan.id]);
  }

  private loadPlans(): void {
    this.planService.list(null, null, null).subscribe((page) => this.plans.set([...page.items]));
  }
}
