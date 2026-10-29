import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { PerformanceReviewCycle } from '../performance-review-cycles/performance-review-cycles.models';
import { PerformanceReviewCycleService } from '../performance-review-cycles/performance-review-cycles.service';
import { GOAL_LEVELS, GOAL_STATUSES, PerformanceGoal } from './goals.models';
import { GoalService } from './goals.service';

@Component({
  selector: 'his-hr-goals-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DynamicFormComponent,
    DataTableCellDirective, DataTableComponent, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'goals.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'goals.list.newGoalTitle' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'goals.list.createGoal' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <gl-data-table
            [items]="goals()"
            [columns]="columns()"
            [lazy]="false"
            [clickableRows]="true"
            [rowKey]="'id'"
            [title]="'goals.list.title' | translate"
            (rowClick)="open($event)"
          >
            <ng-template glCell="status" let-g>
              <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(g.status)">{{ statusLabel(g.status) }}</span>
            </ng-template>
          </gl-data-table>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class GoalsPage {
  private readonly goalService = inject(GoalService);
  private readonly cycleService = inject(PerformanceReviewCycleService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly goalLevels = computed(() => {
    this.translate.currentLang();
    return GOAL_LEVELS.map((l) => ({ value: l.value, label: this.translate.instant(`goals.levels.${l.translationKey}`) }));
  });
  protected readonly goalLevelFieldOptions = computed<readonly FieldOption[]>(() => this.goalLevels().map((l) => ({ id: String(l.value), label: l.label })));
  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((x) => ({ id: x.id, label: `${x.employeeNumber} — ${x.fullName}` })));
  protected readonly cycles = signal<PerformanceReviewCycle[]>([]);
  protected readonly cycleFieldOptions = computed<readonly FieldOption[]>(() => this.cycles().map((c) => ({ id: c.id, label: c.name })));
  protected readonly goals = signal<PerformanceGoal[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<PerformanceGoal>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('goals.list.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'level', header: this.translate.instant('goals.list.level'), cell: (row) => this.levelLabel(row.level) },
      { key: 'description', header: this.translate.instant('goals.list.description'), cell: (row) => row.description },
      { key: 'progress', header: this.translate.instant('goals.list.progress'), cell: (row) => `${row.progressPercent}%` },
      { key: 'due', header: this.translate.instant('goals.list.due'), cell: (row) => row.dueDate },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'cycleId', fieldType: 'select', required: true },
    { key: 'level', fieldType: 'select' },
    { key: 'description', fieldType: 'textarea', required: true },
    { key: 'measurement', fieldType: 'textarea', required: true },
    { key: 'target', fieldType: 'text', required: true },
    { key: 'baseline', fieldType: 'textarea' },
    { key: 'weight', fieldType: 'number', required: true },
    { key: 'dueDate', fieldType: 'date', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'goal', fields: GoalsPage.FIELDS }, { level: '3', weight: 0 });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'goal',
      fields: [
        { ...GoalsPage.FIELDS[0], label: this.translate.instant('goals.list.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('goals.list.selectEmployee') } },
        { ...GoalsPage.FIELDS[1], label: this.translate.instant('goals.list.reviewCycle'), props: { options: this.cycleFieldOptions(), placeholder: this.translate.instant('goals.list.selectCycle') } },
        { ...GoalsPage.FIELDS[2], label: this.translate.instant('goals.list.level'), props: { options: this.goalLevelFieldOptions() } },
        { ...GoalsPage.FIELDS[3], label: this.translate.instant('goals.list.description') },
        { ...GoalsPage.FIELDS[4], label: this.translate.instant('goals.list.measurement') },
        { ...GoalsPage.FIELDS[5], label: this.translate.instant('goals.list.target') },
        { ...GoalsPage.FIELDS[6], label: this.translate.instant('goals.list.baseline'), props: { placeholder: this.translate.instant('goals.list.optionalPlaceholder') } },
        { ...GoalsPage.FIELDS[7], label: this.translate.instant('goals.list.weight') },
        { ...GoalsPage.FIELDS[8], label: this.translate.instant('goals.list.dueDate'), props: { placeholder: this.translate.instant('goals.list.datePlaceholder') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.cycleService.list(null, 1, 200).subscribe((page) => this.cycles.set([...page.items]));
    this.loadGoals();
  }

  protected levelLabel(levelName: string): string {
    const level = GOAL_LEVELS.find((l) => l.name === levelName);
    return level ? this.translate.instant(`goals.levels.${level.translationKey}`) : levelName;
  }

  protected statusLabel(statusName: string): string {
    const status = GOAL_STATUSES.find((s) => s.name === statusName);
    return status ? this.translate.instant(`goals.statuses.${status.translationKey}`) : statusName;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.cycleId) {
      return;
    }

    this.creating.set(true);

    this.goalService
      .create(
        {
          employeeId: value.employeeId,
          cycleId: value.cycleId,
          level: Number(value.level),
          description: value.description,
          measurement: value.measurement,
          target: value.target,
          baseline: value.baseline || null,
          weight: value.weight,
          dueDate: value.dueDate,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('goals.toast.created'));
          this.creating.set(false);
          this.router.navigate(['/goals', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('goals.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(goal: PerformanceGoal): void {
    this.router.navigate(['/goals', goal.id]);
  }

  private loadGoals(): void {
    this.goalService.list(null, null, null, null).subscribe((page) => this.goals.set([...page.items]));
  }
}
