import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent,
  SkeletonComponent, statusBadgeTone, ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PIP_OBJECTIVE_STATUSES, PIP_OUTCOMES, PipObjective, PerformanceImprovementPlan } from './performance-improvement-plans.models';
import { PerformanceImprovementPlanService } from './performance-improvement-plans.service';

const OPEN_OUTCOMES = ['InProgress', 'Extended'];

@Component({
  selector: 'his-hr-performance-improvement-plan-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, DynamicFormComponent, FormsModule,
    DataTableCellDirective, DataTableComponent, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (plan(); as p) {
        <div class="contract-form">
          <h1>{{ p.employeeName }} — {{ 'performanceImprovementPlans.detail.titleSuffix' | translate }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'performanceImprovementPlans.outcome' | translate }}:
              <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(p.outcome)">{{ outcomeLabels()[p.outcome] || p.outcome }}</span>
            </span>
            <div class="contract-form__status-actions">
              @if (isOpen(p)) {
                <gl-button [loading]="actionLoading()" [disabled]="!newEndDateInput" (pressed)="extend(p)">{{ 'performanceImprovementPlans.detail.extend' | translate }}</gl-button>
                <gl-button [loading]="actionLoading()" (pressed)="closeSuccessful(p)">{{ 'performanceImprovementPlans.detail.closeSuccessful' | translate }}</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="closeUnsuccessful(p)">{{ 'performanceImprovementPlans.detail.closeUnsuccessful' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (isOpen(p)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'performanceImprovementPlans.detail.sectionExtendClose' | translate }}</div>
              <div class="contract-form__row">
                <gl-input
                  type="date"
                  [label]="'performanceImprovementPlans.detail.newEndDateLabel' | translate"
                  [(ngModel)]="newEndDateInput"
                  [ngModelOptions]="{ standalone: true }"
                  placeholder="YYYY-MM-DD"
                />
                <gl-input [multiline]="true"
                  [label]="'performanceImprovementPlans.detail.closureNotesFieldLabel' | translate"
                  [(ngModel)]="closureNotesInput"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'performanceImprovementPlans.optionalPlaceholder' | translate"
                />
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'performanceImprovementPlans.detail.sectionDetails' | translate }}</div>
            <p>
              {{ 'performanceImprovementPlans.manager' | translate }}: {{ p.managerName }}
              @if (p.hrRepresentativeName) { &middot; {{ 'performanceImprovementPlans.detail.hrRepShort' | translate }}: {{ p.hrRepresentativeName }} }
            </p>
            <p>{{ 'performanceImprovementPlans.issue' | translate }}: {{ p.issue }}</p>
            <p>{{ 'performanceImprovementPlans.expectedImprovement' | translate }}: {{ p.expectedImprovement }}</p>
            @if (p.supportProvided) { <p>{{ 'performanceImprovementPlans.supportProvided' | translate }}: {{ p.supportProvided }}</p> }
            <p>{{ 'performanceImprovementPlans.period' | translate }}: {{ p.startDate }} – {{ p.endDate }}</p>
            @if (p.closureNotes) { <p>{{ 'performanceImprovementPlans.detail.closureNotesLabel' | translate }}: {{ p.closureNotes }}</p> }
          </section>

          @if (isOpen(p)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'performanceImprovementPlans.detail.addObjective' | translate }}</div>
              <form (ngSubmit)="addObjective(p)" class="master-data-page__form">
                <pf-dynamic-form [definition]="objectiveDefinition()" [form]="objectiveForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingObjective()" [disabled]="!objectiveFormState.valid()" (pressed)="addObjective(p)">{{ 'performanceImprovementPlans.detail.addObjective' | translate }}</gl-button>
                </div>
              </form>
            </section>
          }

          <section class="contract-form__card">
            <gl-data-table
              [items]="p.objectives"
              [columns]="objectiveColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'performanceImprovementPlans.detail.sectionObjectives' | translate"
              [rowActions]="objectiveRowActions()"
            >
              <ng-template glCell="status" let-o>
                <span class="contract-form__badge" [class]="'contract-form__badge--' + badgeTone(o.status)">{{ objectiveStatusLabels()[o.status] || o.status }}</span>
              </ng-template>
            </gl-data-table>
          </section>
        </div>
      } @else {
        <div class="contract-form">
          <div class="contract-form__card">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="contract-form__card">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class PerformanceImprovementPlanDetailPage {
  private readonly planService = inject(PerformanceImprovementPlanService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly plan = signal<PerformanceImprovementPlan | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly addingObjective = signal(false);
  protected readonly completingObjectiveId = signal<string | null>(null);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly outcomeLabels = computed<Record<string, string>>(() => {
    this.translate.currentLang();
    return Object.fromEntries(PIP_OUTCOMES.map((o) => [o.name, this.translate.instant(`performanceImprovementPlans.outcomes.${o.translationKey}`)]));
  });
  protected readonly objectiveStatusLabels = computed<Record<string, string>>(() => {
    this.translate.currentLang();
    return Object.fromEntries(
      PIP_OBJECTIVE_STATUSES.map((s) => [s.name, this.translate.instant(`performanceImprovementPlans.objectiveStatuses.${s.translationKey}`)]),
    );
  });

  protected newEndDateInput = '';
  protected closureNotesInput = '';

  private static readonly OBJECTIVE_FIELDS: readonly FieldDefinition[] = [
    { key: 'description', fieldType: 'textarea', required: true },
    { key: 'targetDate', fieldType: 'date', required: true },
  ];

  protected readonly objectiveForm = buildFormGroup({ id: 'pip-objective', fields: PerformanceImprovementPlanDetailPage.OBJECTIVE_FIELDS });
  protected readonly objectiveFormState = trackFormInstanceState(this.objectiveForm);

  protected readonly objectiveDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'pip-objective',
      fields: [
        { ...PerformanceImprovementPlanDetailPage.OBJECTIVE_FIELDS[0], label: this.translate.instant('performanceImprovementPlans.detail.description') },
        { ...PerformanceImprovementPlanDetailPage.OBJECTIVE_FIELDS[1], label: this.translate.instant('performanceImprovementPlans.detail.targetDate') },
      ],
    };
  });

  private planId!: string;

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.planId = id;
        this.load();
      }
    });
  }

  protected readonly objectiveColumns = computed<DataTableColumn<PipObjective>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'description', header: this.translate.instant('performanceImprovementPlans.detail.description'), alwaysVisible: true, cell: (row) => row.description },
      { key: 'targetDate', header: this.translate.instant('performanceImprovementPlans.detail.targetDate'), cell: (row) => row.targetDate },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly objectiveRowActions = computed<DataTableRowAction<PipObjective>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-check',
        label: this.translate.instant('performanceImprovementPlans.detail.completeObjective'),
        visible: (row) => {
          const plan = this.plan();
          return row.status === 'Open' && !!plan && this.isOpen(plan);
        },
        disabled: (row) => this.completingObjectiveId() === row.id,
        onClick: (row) => this.completeObjective(row),
      },
    ];
  });

  protected isOpen(plan: PerformanceImprovementPlan): boolean {
    return OPEN_OUTCOMES.includes(plan.outcome);
  }

  private load(): void {
    this.newEndDateInput = '';
    this.closureNotesInput = '';
    this.planService.getById(this.planId).subscribe((plan) => this.plan.set(plan));
  }

  protected extend(plan: PerformanceImprovementPlan): void {
    if (!this.newEndDateInput) {
      return;
    }

    this.actionLoading.set(true);

    this.planService.extend(plan.id, this.newEndDateInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('performanceImprovementPlans.toast.extended'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('performanceImprovementPlans.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected closeSuccessful(plan: PerformanceImprovementPlan): void {
    this.closePlan(plan, true);
  }

  protected closeUnsuccessful(plan: PerformanceImprovementPlan): void {
    this.closePlan(plan, false);
  }

  private closePlan(plan: PerformanceImprovementPlan, successful: boolean): void {
    this.actionLoading.set(true);

    this.planService.close(plan.id, successful, this.closureNotesInput || null).subscribe({
      next: () => {
        this.toastService.success(
          this.translate.instant(successful ? 'performanceImprovementPlans.toast.closedSuccessful' : 'performanceImprovementPlans.toast.closedUnsuccessful'),
        );
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('performanceImprovementPlans.toast.closeInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected addObjective(plan: PerformanceImprovementPlan): void {
    if (this.objectiveForm.invalid) {
      return;
    }

    const value = this.objectiveForm.getRawValue();
    this.addingObjective.set(true);

    this.planService.addObjective(plan.id, value.description, value.targetDate).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('performanceImprovementPlans.toast.objectiveAdded'));
        this.addingObjective.set(false);
        this.objectiveForm.reset();
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('performanceImprovementPlans.toast.addObjectiveFailed'));
        this.addingObjective.set(false);
      },
    });
  }

  protected completeObjective(objective: PipObjective): void {
    this.completingObjectiveId.set(objective.id);

    this.planService.completeObjective(objective.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('performanceImprovementPlans.toast.objectiveCompleted'));
        this.completingObjectiveId.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('performanceImprovementPlans.toast.completeObjectiveFailed'));
        this.completingObjectiveId.set(null);
      },
    });
  }
}
