import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, DataTableComponent, statusBadgeTone, ToastService, type DataTableColumn } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, DataTableComponent, HrNavComponent, TranslatePipe],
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

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'careerDevelopment.list.createPlan' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="plans()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'careerDevelopment.list.plansTitle' | translate"
              (rowClick)="open($event)"
            />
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
  private readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((x) => ({ id: x.id, label: `${x.employeeNumber} — ${x.fullName}` })));
  protected readonly positions = signal<Position[]>([]);
  protected readonly positionFieldOptions = computed<readonly FieldOption[]>(() => this.positions().map((x) => ({ id: x.id, label: `${x.code} — ${x.jobName}` })));
  protected readonly plans = signal<CareerDevelopmentPlan[]>([]);
  protected readonly creating = signal(false);

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'careerGoal', fieldType: 'textarea', required: true },
    { key: 'targetPositionId', fieldType: 'select' },
    { key: 'notes', fieldType: 'textarea' },
  ];

  protected readonly form = buildFormGroup({ id: 'career-development', fields: CareerDevelopmentPage.FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'career-development',
      fields: [
        { ...CareerDevelopmentPage.FIELDS[0], label: this.translate.instant('careerDevelopment.list.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('careerDevelopment.list.selectEmployee') } },
        { ...CareerDevelopmentPage.FIELDS[1], label: this.translate.instant('careerDevelopment.list.careerGoal') },
        { ...CareerDevelopmentPage.FIELDS[2], label: this.translate.instant('careerDevelopment.list.targetPositionOptional'), props: { options: this.positionFieldOptions(), filter: true, showClear: true, placeholder: this.translate.instant('careerDevelopment.list.noneOption') } },
        { ...CareerDevelopmentPage.FIELDS[3], label: this.translate.instant('careerDevelopment.list.notes'), props: { placeholder: this.translate.instant('careerDevelopment.list.optionalPlaceholder') } },
      ],
    };
  });

  protected readonly columns = computed<DataTableColumn<CareerDevelopmentPlan>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('careerDevelopment.list.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'careerGoal', header: this.translate.instant('careerDevelopment.list.careerGoal'), cell: (row) => row.careerGoal },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.statusLabel(row.status), tone: (row) => statusBadgeTone(row.status) },
    ];
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
