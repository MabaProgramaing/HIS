import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  InputComponent, ToastService, type DataTableColumn,
  statusBadgeTone,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import {
  FITNESS_FOR_WORK_STATUSES,
  OCCUPATIONAL_ASSESSMENT_TYPES,
  OCCUPATIONAL_HEALTH_ASSESSMENT_STATUSES,
  OccupationalHealthAssessment,
} from './occupational-health.models';
import { OccupationalHealthService } from './occupational-health.service';

type OccupationalHealthTab = 'all' | 'due';
type RowActionKind = 'complete' | 'cancel';

@Component({
  selector: 'his-hr-occupational-health-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    InputComponent,
    DynamicFormComponent,
    FormsModule,
    SelectModule,
    TabsModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'occupationalHealth.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'occupationalHealth.form.title' | translate }}</h2>

            <form (ngSubmit)="schedule()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="scheduling()" [disabled]="!formState.valid()" (pressed)="schedule()">{{ 'occupationalHealth.form.submit' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="assessments()"
              [columns]="columns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'occupationalHealth.list.title' | translate"
              [showFiltersButton]="true"
              [activeFilterSummary]="activeFilterSummary()"
              (clearFilters)="activeTab.set('all'); daysAheadInput = 90; loadAssessments()"
            >
              <ng-template glFilters>
                <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
                  <p-tablist>
                    <p-tab value="all">{{ 'occupationalHealth.list.tabAll' | translate }}</p-tab>
                    <p-tab value="due">{{ 'occupationalHealth.list.tabDue' | translate }}</p-tab>
                  </p-tablist>
                </p-tabs>

                @if (activeTab() === 'due') {
                  <gl-input
                    [label]="'occupationalHealth.list.daysAhead' | translate"
                    type="number"
                    [(ngModel)]="daysAheadInput"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="loadAssessments()"
                  />
                }
              </ng-template>

              <ng-template glCell="actions" let-a>
                @if (activeRowId() === a.id && activeActionKind() === 'complete') {
                  <div class="contract-form__row">
                    <label class="master-data-page__field" for="occ-health-fitness-status-input">
                      {{ 'occupationalHealth.list.fitnessStatus' | translate }}
                      <p-select
                        inputId="occ-health-fitness-status-input"
                        [(ngModel)]="fitnessStatusInput"
                        [ngModelOptions]="{ standalone: true }"
                        [options]="fitnessStatuses()"
                        optionLabel="label"
                        optionValue="value"
                        fluid
                      />
                    </label>
                    <gl-input
                      [label]="'occupationalHealth.list.conductedBy' | translate"
                      [(ngModel)]="conductedByInput"
                      [ngModelOptions]="{ standalone: true }"
                      [required]="true"
                    />
                    @if (fitnessStatusInput === 2) {
                      <gl-input [multiline]="true"
                        [label]="'occupationalHealth.list.restrictionDetails' | translate"
                        [(ngModel)]="restrictionDetailsInput"
                        [ngModelOptions]="{ standalone: true }"
                      />
                      <gl-input
                        type="date"
                        [label]="'occupationalHealth.list.restrictionStart' | translate"
                        [(ngModel)]="restrictionStartDateInput"
                        [ngModelOptions]="{ standalone: true }"
                        placeholder="YYYY-MM-DD"
                      />
                      <gl-input
                        [label]="'occupationalHealth.list.restrictionEnd' | translate"
                        [(ngModel)]="restrictionEndDateInput"
                        [ngModelOptions]="{ standalone: true }"
                        [placeholder]="'occupationalHealth.optionalPlaceholder' | translate"
                      />
                    }
                    <gl-input
                      [label]="'occupationalHealth.list.nextDueDate' | translate"
                      [(ngModel)]="nextAssessmentDueDateInput"
                      [ngModelOptions]="{ standalone: true }"
                      [placeholder]="'occupationalHealth.optionalPlaceholder' | translate"
                    />
                    <gl-button [loading]="actionLoading()" [disabled]="!conductedByInput" (pressed)="completeAssessment(a)">
                      {{ 'common.save' | translate }}
                    </gl-button>
                    <gl-button variant="secondary" (pressed)="cancelRowAction()">{{ 'common.cancel' | translate }}</gl-button>
                  </div>
                } @else if (activeRowId() === a.id && activeActionKind() === 'cancel') {
                  <div class="contract-form__row">
                    <gl-input [multiline]="true"
                      [label]="'occupationalHealth.list.cancellationReason' | translate"
                      [(ngModel)]="cancellationReasonInput"
                      [ngModelOptions]="{ standalone: true }"
                      [required]="true"
                    />
                    <gl-button variant="danger" [loading]="actionLoading()" [disabled]="!cancellationReasonInput" (pressed)="cancelAssessment(a)">
                      {{ 'occupationalHealth.list.confirmCancel' | translate }}
                    </gl-button>
                    <gl-button variant="secondary" (pressed)="cancelRowAction()">{{ 'occupationalHealth.list.back' | translate }}</gl-button>
                  </div>
                } @else if (a.status === 'Scheduled') {
                  <gl-button variant="ghost" (pressed)="startComplete(a)">{{ 'occupationalHealth.list.complete' | translate }}</gl-button>
                  <gl-button variant="ghost" (pressed)="startCancel(a)">{{ 'common.cancel' | translate }}</gl-button>
                }
              </ng-template>
            </gl-data-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class OccupationalHealthPage {
  private readonly occupationalHealthService = inject(OccupationalHealthService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly assessmentTypes = computed(() => {
    this.translate.currentLang();
    return OCCUPATIONAL_ASSESSMENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`occupationalHealth.assessmentTypes.${t.translationKey}`) }));
  });
  protected readonly fitnessStatuses = computed(() => {
    this.translate.currentLang();
    return FITNESS_FOR_WORK_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`occupationalHealth.fitnessStatuses.${s.translationKey}`) }));
  });
  protected readonly assessmentTypeFieldOptions = computed<readonly FieldOption[]>(() => this.assessmentTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((x) => ({ id: x.id, label: `${x.employeeNumber} — ${x.fullName}` })));
  protected readonly assessments = signal<OccupationalHealthAssessment[]>([]);
  protected readonly scheduling = signal(false);
  protected readonly activeTab = signal<OccupationalHealthTab>('all');
  protected readonly activeRowId = signal<string | null>(null);
  protected readonly activeActionKind = signal<RowActionKind | null>(null);
  protected readonly actionLoading = signal(false);

  protected readonly columns = computed<DataTableColumn<OccupationalHealthAssessment>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('occupationalHealth.list.columnEmployee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.assessmentTypeLabel(row.assessmentType) },
      { key: 'scheduled', header: this.translate.instant('occupationalHealth.list.columnScheduled'), cell: (row) => row.scheduledDate },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.assessmentStatusLabel(row.status), tone: (row) => statusBadgeTone(row.status) },
      { key: 'fitness', header: this.translate.instant('occupationalHealth.list.columnFitness'), cell: (row) => this.fitnessStatusLabel(row.fitnessStatus) },
      { key: 'actions', header: this.translate.instant('common.actions'), exportable: false },
    ];
  });

  protected readonly activeFilterSummary = computed(() => {
    this.translate.currentLang();
    const summary: string[] = [];
    if (this.activeTab() === 'due') {
      summary.push(this.translate.instant('occupationalHealth.list.tabDue'));
    }
    return summary;
  });

  protected daysAheadInput = 90;
  protected fitnessStatusInput = 0;
  protected conductedByInput = '';
  protected restrictionDetailsInput = '';
  protected restrictionStartDateInput = '';
  protected restrictionEndDateInput = '';
  protected nextAssessmentDueDateInput = '';
  protected cancellationReasonInput = '';

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'assessmentType', fieldType: 'select' },
    { key: 'scheduledDate', fieldType: 'date', required: true },
    { key: 'notes', fieldType: 'textarea' },
  ];

  protected readonly form = buildFormGroup({ id: 'occupational-health', fields: OccupationalHealthPage.FIELDS }, { assessmentType: '0' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'occupational-health',
      fields: [
        { ...OccupationalHealthPage.FIELDS[0], label: this.translate.instant('occupationalHealth.form.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('occupationalHealth.form.selectEmployee') } },
        { ...OccupationalHealthPage.FIELDS[1], label: this.translate.instant('occupationalHealth.form.assessmentType'), props: { options: this.assessmentTypeFieldOptions() } },
        { ...OccupationalHealthPage.FIELDS[2], label: this.translate.instant('occupationalHealth.form.scheduledDate') },
        { ...OccupationalHealthPage.FIELDS[3], label: this.translate.instant('occupationalHealth.form.notes'), props: { placeholder: this.translate.instant('occupationalHealth.optionalPlaceholder') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadAssessments();
  }

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.setTab(value as OccupationalHealthTab);
    }
  }

  protected setTab(tab: OccupationalHealthTab): void {
    this.activeTab.set(tab);
    this.loadAssessments();
  }

  protected assessmentTypeLabel(typeName: string): string {
    const match = OCCUPATIONAL_ASSESSMENT_TYPES.find((t) => t.name === typeName);
    return match ? this.translate.instant(`occupationalHealth.assessmentTypes.${match.translationKey}`) : typeName;
  }

  protected assessmentStatusLabel(status: string): string {
    const match = OCCUPATIONAL_HEALTH_ASSESSMENT_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`occupationalHealth.assessmentStatuses.${match.translationKey}`) : status;
  }

  protected fitnessStatusLabel(status: string | null): string {
    if (!status) {
      return '—';
    }

    const match = FITNESS_FOR_WORK_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`occupationalHealth.fitnessStatuses.${match.translationKey}`) : status;
  }

  protected schedule(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.scheduling.set(true);

    this.occupationalHealthService
      .schedule(
        { employeeId: value.employeeId, assessmentType: Number(value.assessmentType), scheduledDate: value.scheduledDate, notes: value.notes || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('occupationalHealth.toast.scheduled'));
          this.form.reset({ assessmentType: '0' });
          this.scheduling.set(false);
          this.loadAssessments();
        },
        error: () => {
          this.toastService.error(this.translate.instant('occupationalHealth.toast.scheduleFailed'));
          this.scheduling.set(false);
        },
      });
  }

  protected startComplete(assessment: OccupationalHealthAssessment): void {
    this.activeRowId.set(assessment.id);
    this.activeActionKind.set('complete');
    this.fitnessStatusInput = 0;
    this.conductedByInput = '';
    this.restrictionDetailsInput = '';
    this.restrictionStartDateInput = '';
    this.restrictionEndDateInput = '';
    this.nextAssessmentDueDateInput = '';
  }

  protected startCancel(assessment: OccupationalHealthAssessment): void {
    this.activeRowId.set(assessment.id);
    this.activeActionKind.set('cancel');
    this.cancellationReasonInput = '';
  }

  protected cancelRowAction(): void {
    this.activeRowId.set(null);
    this.activeActionKind.set(null);
  }

  protected completeAssessment(assessment: OccupationalHealthAssessment): void {
    if (!this.conductedByInput) {
      return;
    }

    this.actionLoading.set(true);

    this.occupationalHealthService
      .complete(
        assessment.id,
        this.fitnessStatusInput,
        this.conductedByInput,
        this.fitnessStatusInput === 2 ? this.restrictionDetailsInput || null : null,
        this.fitnessStatusInput === 2 ? this.restrictionStartDateInput || null : null,
        this.fitnessStatusInput === 2 ? this.restrictionEndDateInput || null : null,
        this.nextAssessmentDueDateInput || null,
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('occupationalHealth.toast.completed'));
          this.actionLoading.set(false);
          this.cancelRowAction();
          this.loadAssessments();
        },
        error: () => {
          this.toastService.error(this.translate.instant('occupationalHealth.toast.completeFailed'));
          this.actionLoading.set(false);
        },
      });
  }

  protected cancelAssessment(assessment: OccupationalHealthAssessment): void {
    if (!this.cancellationReasonInput) {
      return;
    }

    this.actionLoading.set(true);

    this.occupationalHealthService.cancel(assessment.id, this.cancellationReasonInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('occupationalHealth.toast.cancelled'));
        this.actionLoading.set(false);
        this.cancelRowAction();
        this.loadAssessments();
      },
      error: () => {
        this.toastService.error(this.translate.instant('occupationalHealth.toast.cancelFailed'));
        this.actionLoading.set(false);
      },
    });
  }

  protected loadAssessments(): void {
    if (this.activeTab() === 'due') {
      this.occupationalHealthService.listDue(this.daysAheadInput || 90, 1, 50).subscribe((page) => this.assessments.set([...page.items]));
    } else {
      this.occupationalHealthService.list(null, 1, 50).subscribe((page) => this.assessments.set([...page.items]));
    }
  }
}
