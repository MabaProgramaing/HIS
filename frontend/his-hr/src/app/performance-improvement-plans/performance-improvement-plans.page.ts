import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, DataTableComponent, ToastService, type DataTableColumn } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PIP_OUTCOMES, PerformanceImprovementPlan } from './performance-improvement-plans.models';
import { PerformanceImprovementPlanService } from './performance-improvement-plans.service';

@Component({
  selector: 'his-hr-performance-improvement-plans-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, DataTableComponent, HrNavComponent, TranslatePipe],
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

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'performanceImprovementPlans.list.createPlan' | translate }}</gl-button>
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
              [title]="'performanceImprovementPlans.list.sectionPlans' | translate"
              (rowClick)="open($event)"
            />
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
  private readonly translate = inject(TranslateService);

  protected readonly outcomeLabels = computed<Record<string, string>>(() => {
    this.translate.currentLang();
    return Object.fromEntries(PIP_OUTCOMES.map((o) => [o.name, this.translate.instant(`performanceImprovementPlans.outcomes.${o.translationKey}`)]));
  });

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((x) => ({ id: x.id, label: `${x.employeeNumber} — ${x.fullName}` })));
  protected readonly columns = computed<DataTableColumn<PerformanceImprovementPlan>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('performanceImprovementPlans.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'manager', header: this.translate.instant('performanceImprovementPlans.manager'), cell: (row) => row.managerName },
      { key: 'issue', header: this.translate.instant('performanceImprovementPlans.issue'), cell: (row) => row.issue },
      { key: 'period', header: this.translate.instant('performanceImprovementPlans.period'), cell: (row) => `${row.startDate} – ${row.endDate}` },
      { key: 'outcome', header: this.translate.instant('performanceImprovementPlans.outcome'), cell: (row) => this.outcomeLabels()[row.outcome] || row.outcome },
    ];
  });

  protected readonly plans = signal<PerformanceImprovementPlan[]>([]);
  protected readonly creating = signal(false);

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'managerId', fieldType: 'select', required: true },
    { key: 'hrRepresentativeId', fieldType: 'select' },
    { key: 'issue', fieldType: 'textarea', required: true },
    { key: 'expectedImprovement', fieldType: 'textarea', required: true },
    { key: 'supportProvided', fieldType: 'textarea' },
    { key: 'startDate', fieldType: 'date', required: true },
    { key: 'endDate', fieldType: 'date', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'performance-improvement-plan', fields: PerformanceImprovementPlansPage.FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'performance-improvement-plan',
      fields: [
        { ...PerformanceImprovementPlansPage.FIELDS[0], label: this.translate.instant('performanceImprovementPlans.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('performanceImprovementPlans.list.selectEmployee') } },
        { ...PerformanceImprovementPlansPage.FIELDS[1], label: this.translate.instant('performanceImprovementPlans.manager'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('performanceImprovementPlans.list.selectManager') } },
        { ...PerformanceImprovementPlansPage.FIELDS[2], label: this.translate.instant('performanceImprovementPlans.list.hrRepresentativeLabel'), props: { options: this.employeeFieldOptions(), filter: true, showClear: true, placeholder: this.translate.instant('performanceImprovementPlans.list.noneOption') } },
        { ...PerformanceImprovementPlansPage.FIELDS[3], label: this.translate.instant('performanceImprovementPlans.issue') },
        { ...PerformanceImprovementPlansPage.FIELDS[4], label: this.translate.instant('performanceImprovementPlans.expectedImprovement') },
        { ...PerformanceImprovementPlansPage.FIELDS[5], label: this.translate.instant('performanceImprovementPlans.supportProvided'), props: { placeholder: this.translate.instant('performanceImprovementPlans.optionalPlaceholder') } },
        { ...PerformanceImprovementPlansPage.FIELDS[6], label: this.translate.instant('performanceImprovementPlans.list.startDate') },
        { ...PerformanceImprovementPlansPage.FIELDS[7], label: this.translate.instant('performanceImprovementPlans.list.endDate') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
