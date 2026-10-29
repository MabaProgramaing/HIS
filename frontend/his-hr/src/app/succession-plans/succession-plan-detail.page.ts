import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, InputComponent, SelectComponent, SkeletonComponent,
  ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { POTENTIAL_RATINGS, READINESS_LEVELS, RISK_LEVELS, SuccessionCandidate, SuccessionPlan } from './succession-plans.models';
import { SuccessionPlanService } from './succession-plans.service';

@Component({
  selector: 'his-hr-succession-plan-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DataTableComponent, InputComponent, SelectComponent, SkeletonComponent, DynamicFormComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (plan(); as p) {
        <div class="contract-form">
          <h1>{{ p.positionCode }}</h1>

          <div class="contract-form__status-bar">
            <span>
              {{ 'common.status' | translate }}: <strong>{{ (p.isActive ? 'common.active' : 'common.inactive') | translate }}</strong> &middot;
              {{ 'successionPlans.fields.risk' | translate }}: <strong>{{ riskLevelLabel(p.riskOfVacancy) }}</strong>
            </span>
            <div class="contract-form__status-actions">
              @if (p.isActive) {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="deactivate()">{{ 'common.deactivate' | translate }}</gl-button>
              } @else {
                <gl-button [loading]="actionLoading()" (pressed)="activate()">{{ 'common.activate' | translate }}</gl-button>
              }
            </div>
          </div>

          <div class="contract-form__tabs" role="tablist">
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'overview'"
              (click)="activeTab.set('overview')"
            >
              <i class="pi pi-eye" aria-hidden="true"></i>
              {{ 'successionPlans.detail.tabs.overview' | translate }}
            </button>
            <button
              type="button"
              role="tab"
              class="contract-form__tab"
              [class.contract-form__tab--active]="activeTab() === 'candidates'"
              (click)="activeTab.set('candidates')"
            >
              <i class="pi pi-users" aria-hidden="true"></i>
              {{ 'successionPlans.detail.tabs.candidates' | translate }}
            </button>
          </div>

          @if (activeTab() === 'overview') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'successionPlans.fields.currentHolder' | translate }}</div>
              <div class="contract-form__row">
                <gl-select
                  [label]="'successionPlans.fields.currentHolder' | translate"
                  [(ngModel)]="currentHolderInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'successionPlans.fields.vacantPlaceholder' | translate"
                  [showClear]="true"
                  [filter]="true"
                />
                <gl-button [loading]="savingHolder()" (pressed)="saveCurrentHolder()">{{ 'successionPlans.detail.saveCurrentHolderButton' | translate }}</gl-button>
              </div>
            </section>

            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'successionPlans.fields.riskOfVacancy' | translate }}</div>
              <div class="contract-form__row">
                <gl-select
                  [label]="'successionPlans.detail.riskLevel' | translate"
                  [(ngModel)]="riskInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="riskLevels()"
                  optionLabel="label"
                  optionValue="value"
                />
                <gl-input [multiline]="true" [label]="'successionPlans.fields.notes' | translate" [(ngModel)]="riskNotesInput" [ngModelOptions]="{ standalone: true }" [placeholder]="'successionPlans.fields.optionalPlaceholder' | translate" />
              </div>
              <div class="master-data-page__form-actions">
                <gl-button [loading]="savingRisk()" (pressed)="saveRisk()">{{ 'successionPlans.detail.saveRiskButton' | translate }}</gl-button>
              </div>
            </section>
          }

          @if (activeTab() === 'candidates') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'successionPlans.detail.addCandidateTitle' | translate }}</div>
              <form (ngSubmit)="addCandidate(p)" class="master-data-page__form">
                <pf-dynamic-form [definition]="candidateFormDefinition()" [form]="candidateForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingCandidate()" [disabled]="!candidateFormState.valid()" (pressed)="addCandidate(p)">{{ 'successionPlans.detail.addCandidateTitle' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="contract-form__card">
              <gl-data-table
                [items]="p.candidates"
                [columns]="candidateColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'successionPlans.detail.candidatesTitle' | translate"
                [rowActions]="candidateRowActions()"
              />

              @if (editingCandidate(); as ec) {
                <h3 class="master-data-page__card-title">{{ 'successionPlans.detail.editAssessmentTitle' | translate }} — {{ ec.employeeName }}</h3>
                <form (ngSubmit)="saveCandidateAssessment(ec)" class="master-data-page__form">
                  <pf-dynamic-form [definition]="editFormDefinition()" [form]="editForm" />
                  <div class="master-data-page__form-actions">
                    <gl-button variant="secondary" (pressed)="cancelEditCandidate()">{{ 'common.cancel' | translate }}</gl-button>
                    <gl-button [loading]="savingCandidateAssessment()" (pressed)="saveCandidateAssessment(ec)">{{ 'successionPlans.detail.saveAssessmentButton' | translate }}</gl-button>
                  </div>
                </form>
              }
            </section>
          }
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
export class SuccessionPlanDetailPage {
  private readonly planService = inject(SuccessionPlanService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly riskLevels = computed(() => {
    this.translate.currentLang();
    return RISK_LEVELS.map((r) => ({ value: r.value, label: this.translate.instant(`successionPlans.riskLevels.${r.translationKey}`) }));
  });
  protected readonly riskLevelFieldOptions = computed<readonly FieldOption[]>(() => this.riskLevels().map((r) => ({ id: String(r.value), label: r.label })));
  protected readonly readinessLevels = computed(() => {
    this.translate.currentLang();
    return READINESS_LEVELS.map((r) => ({ value: r.value, label: this.translate.instant(`successionPlans.readinessLevels.${r.translationKey}`) }));
  });
  protected readonly readinessLevelFieldOptions = computed<readonly FieldOption[]>(() => this.readinessLevels().map((r) => ({ id: String(r.value), label: r.label })));
  protected readonly potentialRatings = computed(() => {
    this.translate.currentLang();
    return POTENTIAL_RATINGS.map((r) => ({ value: r.value, label: this.translate.instant(`successionPlans.potentialRatings.${r.translationKey}`) }));
  });
  protected readonly potentialRatingFieldOptions = computed<readonly FieldOption[]>(() => this.potentialRatings().map((r) => ({ id: String(r.value), label: r.label })));

  protected readonly candidateColumns = computed<DataTableColumn<SuccessionCandidate>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employeeName', header: this.translate.instant('successionPlans.fields.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'readinessLevel', header: this.translate.instant('successionPlans.fields.readiness'), cell: (row) => this.readinessLevelLabel(row.readinessLevel) },
      { key: 'potentialRating', header: this.translate.instant('successionPlans.fields.potential'), cell: (row) => this.potentialRatingLabel(row.potentialRating) },
      { key: 'retentionRisk', header: this.translate.instant('successionPlans.fields.retentionRisk'), cell: (row) => this.riskLevelLabel(row.retentionRisk) },
    ];
  });

  protected readonly candidateRowActions = computed<DataTableRowAction<SuccessionCandidate>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('successionPlans.detail.editButton'),
        onClick: (candidate) => this.editCandidate(candidate),
      },
    ];
  });

  protected readonly activeTab = signal<'overview' | 'candidates'>('overview');
  protected readonly plan = signal<SuccessionPlan | null>(null);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly actionLoading = signal(false);
  protected readonly savingHolder = signal(false);
  protected readonly savingRisk = signal(false);
  protected readonly addingCandidate = signal(false);
  protected readonly editingCandidate = signal<SuccessionCandidate | null>(null);
  protected readonly savingCandidateAssessment = signal(false);

  protected currentHolderInput: string | null = null;
  protected riskInput = 1;
  protected riskNotesInput = '';

  private static readonly CANDIDATE_FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'readinessLevel', fieldType: 'select' },
    { key: 'potentialRating', fieldType: 'select' },
    { key: 'retentionRisk', fieldType: 'select' },
    { key: 'developmentNeeds', fieldType: 'textarea' },
  ];
  private static readonly EDIT_FIELDS: readonly FieldDefinition[] = [
    { key: 'readinessLevel', fieldType: 'select' },
    { key: 'potentialRating', fieldType: 'select' },
    { key: 'retentionRisk', fieldType: 'select' },
    { key: 'developmentNeeds', fieldType: 'textarea' },
  ];

  protected readonly candidateForm = buildFormGroup(
    { id: 'succession-candidate', fields: SuccessionPlanDetailPage.CANDIDATE_FIELDS },
    { readinessLevel: '4', potentialRating: '1', retentionRisk: '1' },
  );
  protected readonly candidateFormState = trackFormInstanceState(this.candidateForm);

  protected readonly candidateFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'succession-candidate',
      fields: [
        { ...SuccessionPlanDetailPage.CANDIDATE_FIELDS[0], label: this.translate.instant('successionPlans.fields.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('successionPlans.detail.selectEmployeePlaceholder') } },
        { ...SuccessionPlanDetailPage.CANDIDATE_FIELDS[1], label: this.translate.instant('successionPlans.fields.readiness'), props: { options: this.readinessLevelFieldOptions() } },
        { ...SuccessionPlanDetailPage.CANDIDATE_FIELDS[2], label: this.translate.instant('successionPlans.fields.potential'), props: { options: this.potentialRatingFieldOptions() } },
        { ...SuccessionPlanDetailPage.CANDIDATE_FIELDS[3], label: this.translate.instant('successionPlans.fields.retentionRisk'), props: { options: this.riskLevelFieldOptions() } },
        { ...SuccessionPlanDetailPage.CANDIDATE_FIELDS[4], label: this.translate.instant('successionPlans.fields.developmentNeeds'), props: { placeholder: this.translate.instant('successionPlans.fields.optionalPlaceholder') } },
      ],
    };
  });

  protected readonly editForm = buildFormGroup(
    { id: 'succession-candidate-edit', fields: SuccessionPlanDetailPage.EDIT_FIELDS },
    { readinessLevel: '4', potentialRating: '1', retentionRisk: '1' },
  );
  protected readonly editFormState = trackFormInstanceState(this.editForm);

  protected readonly editFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'succession-candidate-edit',
      fields: [
        { ...SuccessionPlanDetailPage.EDIT_FIELDS[0], label: this.translate.instant('successionPlans.fields.readiness'), props: { options: this.readinessLevelFieldOptions() } },
        { ...SuccessionPlanDetailPage.EDIT_FIELDS[1], label: this.translate.instant('successionPlans.fields.potential'), props: { options: this.potentialRatingFieldOptions() } },
        { ...SuccessionPlanDetailPage.EDIT_FIELDS[2], label: this.translate.instant('successionPlans.fields.retentionRisk'), props: { options: this.riskLevelFieldOptions() } },
        { ...SuccessionPlanDetailPage.EDIT_FIELDS[3], label: this.translate.instant('successionPlans.fields.developmentNeeds'), props: { placeholder: this.translate.instant('successionPlans.fields.optionalPlaceholder') } },
      ],
    };
  });

  private planId!: string;

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.planId = id;
        this.load();
      }
    });
  }

  protected riskLevelLabel(name: string): string {
    const level = RISK_LEVELS.find((r) => r.name === name);
    return level ? this.translate.instant(`successionPlans.riskLevels.${level.translationKey}`) : name;
  }

  protected readinessLevelLabel(name: string): string {
    const level = READINESS_LEVELS.find((r) => r.name === name);
    return level ? this.translate.instant(`successionPlans.readinessLevels.${level.translationKey}`) : name;
  }

  protected potentialRatingLabel(name: string): string {
    const rating = POTENTIAL_RATINGS.find((r) => r.name === name);
    return rating ? this.translate.instant(`successionPlans.potentialRatings.${rating.translationKey}`) : name;
  }

  private load(): void {
    this.editingCandidate.set(null);

    this.planService.getById(this.planId).subscribe((plan) => {
      this.plan.set(plan);
      this.currentHolderInput = plan.currentHolderEmployeeId;
      this.riskInput = RISK_LEVELS.find((r) => r.name === plan.riskOfVacancy)?.value ?? 1;
      this.riskNotesInput = plan.notes ?? '';
    });
  }

  protected activate(): void {
    this.runAction(this.planService.activate(this.planId), this.translate.instant('successionPlans.toast.activated'));
  }

  protected deactivate(): void {
    this.runAction(this.planService.deactivate(this.planId), this.translate.instant('successionPlans.toast.deactivated'));
  }

  private runAction(request$: Observable<void>, successMessage: string): void {
    this.actionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('successionPlans.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected saveCurrentHolder(): void {
    this.savingHolder.set(true);

    this.planService.updateCurrentHolder(this.planId, this.currentHolderInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('successionPlans.toast.currentHolderUpdated'));
        this.savingHolder.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('successionPlans.toast.currentHolderUpdateFailed'));
        this.savingHolder.set(false);
      },
    });
  }

  protected saveRisk(): void {
    this.savingRisk.set(true);

    this.planService.updateRisk(this.planId, this.riskInput, this.riskNotesInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('successionPlans.toast.riskUpdated'));
        this.savingRisk.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('successionPlans.toast.riskUpdateFailed'));
        this.savingRisk.set(false);
      },
    });
  }

  protected addCandidate(plan: SuccessionPlan): void {
    if (this.candidateForm.invalid) {
      return;
    }

    const value = this.candidateForm.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.addingCandidate.set(true);

    this.planService
      .addCandidate(plan.id, {
        employeeId: value.employeeId,
        readinessLevel: Number(value.readinessLevel),
        potentialRating: Number(value.potentialRating),
        retentionRisk: Number(value.retentionRisk),
        developmentNeeds: value.developmentNeeds || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('successionPlans.toast.candidateAdded'));
          this.addingCandidate.set(false);
          this.candidateForm.reset({ readinessLevel: '4', potentialRating: '1', retentionRisk: '1' });
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('successionPlans.toast.candidateAddFailed'));
          this.addingCandidate.set(false);
        },
      });
  }

  protected editCandidate(candidate: SuccessionCandidate): void {
    this.editingCandidate.set(candidate);
    this.editForm.reset({
      readinessLevel: String(READINESS_LEVELS.find((r) => r.name === candidate.readinessLevel)?.value ?? 4),
      potentialRating: String(POTENTIAL_RATINGS.find((r) => r.name === candidate.potentialRating)?.value ?? 1),
      retentionRisk: String(RISK_LEVELS.find((r) => r.name === candidate.retentionRisk)?.value ?? 1),
      developmentNeeds: candidate.developmentNeeds ?? '',
    });
  }

  protected cancelEditCandidate(): void {
    this.editingCandidate.set(null);
  }

  protected saveCandidateAssessment(candidate: SuccessionCandidate): void {
    if (this.editForm.invalid) {
      return;
    }

    const value = this.editForm.getRawValue();
    this.savingCandidateAssessment.set(true);

    this.planService
      .updateCandidateAssessment(candidate.id, {
        readinessLevel: Number(value.readinessLevel),
        potentialRating: Number(value.potentialRating),
        retentionRisk: Number(value.retentionRisk),
        developmentNeeds: value.developmentNeeds || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('successionPlans.toast.assessmentUpdated'));
          this.savingCandidateAssessment.set(false);
          this.editingCandidate.set(null);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('successionPlans.toast.assessmentUpdateFailed'));
          this.savingCandidateAssessment.set(false);
        },
      });
  }
}
