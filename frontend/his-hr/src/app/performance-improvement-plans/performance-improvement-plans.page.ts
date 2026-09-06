import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PIP_OUTCOMES, PerformanceImprovementPlan } from './performance-improvement-plans.models';
import { PerformanceImprovementPlanService } from './performance-improvement-plans.service';

@Component({
  selector: 'his-hr-performance-improvement-plans-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'performanceImprovementPlans.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'performanceImprovementPlans.list.newPlan' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="pip-employee-id">
                {{ 'performanceImprovementPlans.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="pip-employee-id"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'performanceImprovementPlans.list.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="pip-manager-id">
                {{ 'performanceImprovementPlans.manager' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="pip-manager-id"
                  formControlName="managerId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'performanceImprovementPlans.list.selectManager' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <label class="master-data-page__field" for="pip-hr-representative-id">
                {{ 'performanceImprovementPlans.list.hrRepresentativeLabel' | translate }}
                <p-select
                  inputId="pip-hr-representative-id"
                  formControlName="hrRepresentativeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'performanceImprovementPlans.list.noneOption' | translate"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>

              <gl-input [label]="'performanceImprovementPlans.issue' | translate" formControlName="issue" [required]="true" />
              <gl-input [label]="'performanceImprovementPlans.expectedImprovement' | translate" formControlName="expectedImprovement" [required]="true" />
              <gl-input
                [label]="'performanceImprovementPlans.supportProvided' | translate"
                formControlName="supportProvided"
                [placeholder]="'performanceImprovementPlans.optionalPlaceholder' | translate"
              />

              <div class="eval-page__row">
                <gl-input type="date" [label]="'performanceImprovementPlans.list.startDate' | translate" formControlName="startDate" [required]="true" placeholder="YYYY-MM-DD" />
                <gl-input type="date" [label]="'performanceImprovementPlans.list.endDate' | translate" formControlName="endDate" [required]="true" placeholder="YYYY-MM-DD" />
              </div>

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'performanceImprovementPlans.list.createPlan' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'performanceImprovementPlans.list.sectionPlans' | translate }}</h2>

            <p-table [value]="plans()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'performanceImprovementPlans.employee' | translate }}</th>
                  <th>{{ 'performanceImprovementPlans.manager' | translate }}</th>
                  <th>{{ 'performanceImprovementPlans.issue' | translate }}</th>
                  <th>{{ 'performanceImprovementPlans.period' | translate }}</th>
                  <th>{{ 'performanceImprovementPlans.outcome' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-p>
                <tr (click)="open(p)" class="master-data-page__row">
                  <td>{{ p.employeeName }}</td>
                  <td>{{ p.managerName }}</td>
                  <td>{{ p.issue }}</td>
                  <td>{{ p.startDate }} – {{ p.endDate }}</td>
                  <td>{{ outcomeLabels()[p.outcome] || p.outcome }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="master-data-page__empty">{{ 'performanceImprovementPlans.list.noResults' | translate }}</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class PerformanceImprovementPlansPage {
  private readonly planService = inject(PerformanceImprovementPlanService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly outcomeLabels = computed<Record<string, string>>(() => {
    this.translate.currentLang();
    return Object.fromEntries(PIP_OUTCOMES.map((o) => [o.name, this.translate.instant(`performanceImprovementPlans.outcomes.${o.translationKey}`)]));
  });

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly plans = signal<PerformanceImprovementPlan[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    managerId: [null as string | null, Validators.required],
    hrRepresentativeId: [null as string | null],
    issue: ['', Validators.required],
    expectedImprovement: ['', Validators.required],
    supportProvided: [''],
    startDate: ['', Validators.required],
    endDate: ['', Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadPlans();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.managerId) {
      return;
    }

    this.creating.set(true);

    this.planService
      .create(
        {
          employeeId: value.employeeId,
          managerId: value.managerId,
          issue: value.issue,
          expectedImprovement: value.expectedImprovement,
          supportProvided: value.supportProvided || null,
          startDate: value.startDate,
          endDate: value.endDate,
          hrRepresentativeId: value.hrRepresentativeId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('performanceImprovementPlans.toast.created'));
          this.creating.set(false);
          this.router.navigate(['/performance-improvement-plans', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('performanceImprovementPlans.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(plan: PerformanceImprovementPlan): void {
    this.router.navigate(['/performance-improvement-plans', plan.id]);
  }

  private loadPlans(): void {
    this.planService.list(null, null).subscribe((page) => this.plans.set([...page.items]));
  }
}
