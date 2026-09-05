import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TableModule } from 'primeng/table';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import { CAREER_DEVELOPMENT_PLAN_STATUSES, CareerDevelopmentPlan } from './career-development.models';
import { CareerDevelopmentService } from './career-development.service';

@Component({
  selector: 'his-hr-career-development-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, TableModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'careerDevelopment.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'careerDevelopment.list.newPlanTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="career-employee-id">
                {{ 'careerDevelopment.list.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="career-employee-id"
                  formControlName="employeeId"
                  [options]="employeeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'careerDevelopment.list.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>

              <gl-input [label]="'careerDevelopment.list.careerGoal' | translate" formControlName="careerGoal" [required]="true" />

              <label class="master-data-page__field" for="career-target-position-id">
                {{ 'careerDevelopment.list.targetPositionOptional' | translate }}
                <p-select
                  inputId="career-target-position-id"
                  formControlName="targetPositionId"
                  [options]="positionOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'careerDevelopment.list.noneOption' | translate"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>

              <gl-input [label]="'careerDevelopment.list.notes' | translate" formControlName="notes" [placeholder]="'careerDevelopment.list.optionalPlaceholder' | translate" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'careerDevelopment.list.createPlan' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'careerDevelopment.list.plansTitle' | translate }}</h2>

            <p-table [value]="plans()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'careerDevelopment.list.employee' | translate }}</th>
                  <th>{{ 'careerDevelopment.list.careerGoal' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-p>
                <tr (click)="open(p)" class="master-data-page__row">
                  <td>{{ p.employeeName }}</td>
                  <td>{{ p.careerGoal }}</td>
                  <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(p.status)">{{ statusLabel(p.status) }}</span></td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="3" class="master-data-page__empty">{{ 'careerDevelopment.list.noResults' | translate }}</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class CareerDevelopmentPage {
  private readonly planService = inject(CareerDevelopmentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly positionService = inject(PositionService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly positions = signal<Position[]>([]);
  protected readonly positionOptions = computed(() => this.positions().map((x) => ({ label: `${x.code} — ${x.jobName}`, value: x.id })));
  protected readonly plans = signal<CareerDevelopmentPlan[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    careerGoal: ['', Validators.required],
    targetPositionId: [null as string | null],
    notes: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.positionService.list(null, null, null, null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    this.loadPlans();
  }

  protected statusLabel(statusName: string): string {
    const status = CAREER_DEVELOPMENT_PLAN_STATUSES.find((s) => s.name === statusName);
    return status ? this.translate.instant(`careerDevelopment.statuses.${status.translationKey}`) : statusName;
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

    this.planService
      .create(
        { employeeId: value.employeeId, careerGoal: value.careerGoal, targetPositionId: value.targetPositionId, notes: value.notes || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('careerDevelopment.toast.created'));
          this.creating.set(false);
          this.router.navigate(['/career-development', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('careerDevelopment.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(plan: CareerDevelopmentPlan): void {
    this.router.navigate(['/career-development', plan.id]);
  }

  private loadPlans(): void {
    this.planService.list(null, null).subscribe((page) => this.plans.set([...page.items]));
  }
}
