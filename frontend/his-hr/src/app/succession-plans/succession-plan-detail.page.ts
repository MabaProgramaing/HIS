import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { POTENTIAL_RATINGS, READINESS_LEVELS, RISK_LEVELS, SuccessionCandidate, SuccessionPlan } from './succession-plans.models';
import { SuccessionPlanService } from './succession-plans.service';

@Component({
  selector: 'his-hr-succession-plan-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, SkeletonComponent, ReactiveFormsModule, FormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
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

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'successionPlans.fields.currentHolder' | translate }}</div>
            <div class="contract-form__row">
              <label class="master-data-page__field" for="succession-current-holder-input">
                {{ 'successionPlans.fields.currentHolder' | translate }}
                <p-select
                  inputId="succession-current-holder-input"
                  [(ngModel)]="currentHolderInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'successionPlans.fields.vacantPlaceholder' | translate"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-button [loading]="savingHolder()" (pressed)="saveCurrentHolder()">{{ 'successionPlans.detail.saveCurrentHolderButton' | translate }}</gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'successionPlans.fields.riskOfVacancy' | translate }}</div>
            <div class="contract-form__row">
              <label class="master-data-page__field" for="succession-risk-input">
                {{ 'successionPlans.detail.riskLevel' | translate }}
                <p-select
                  inputId="succession-risk-input"
                  [(ngModel)]="riskInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="riskLevels()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <gl-input [label]="'successionPlans.fields.notes' | translate" [(ngModel)]="riskNotesInput" [ngModelOptions]="{ standalone: true }" [placeholder]="'successionPlans.fields.optionalPlaceholder' | translate" />
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="savingRisk()" (pressed)="saveRisk()">{{ 'successionPlans.detail.saveRiskButton' | translate }}</gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'successionPlans.detail.addCandidateTitle' | translate }}</div>
            <form [formGroup]="candidateForm" (ngSubmit)="addCandidate(p)" class="master-data-page__form">
              <label class="master-data-page__field" for="succession-employee-id">
                {{ 'successionPlans.fields.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="succession-employee-id"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'successionPlans.detail.selectEmployeePlaceholder' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <div class="contract-form__row">
                <label class="master-data-page__field" for="succession-readiness-level">
                  {{ 'successionPlans.fields.readiness' | translate }}
                  <p-select
                    inputId="succession-readiness-level"
                    formControlName="readinessLevel"
                    [options]="readinessLevels()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="succession-potential-rating">
                  {{ 'successionPlans.fields.potential' | translate }}
                  <p-select
                    inputId="succession-potential-rating"
                    formControlName="potentialRating"
                    [options]="potentialRatings()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
              </div>
              <label class="master-data-page__field" for="succession-retention-risk">
                {{ 'successionPlans.fields.retentionRisk' | translate }}
                <p-select
                  inputId="succession-retention-risk"
                  formControlName="retentionRisk"
                  [options]="riskLevels()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <gl-input [label]="'successionPlans.fields.developmentNeeds' | translate" formControlName="developmentNeeds" [placeholder]="'successionPlans.fields.optionalPlaceholder' | translate" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="addingCandidate()" [disabled]="candidateForm.invalid" (pressed)="addCandidate(p)">{{ 'successionPlans.detail.addCandidateTitle' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'successionPlans.detail.candidatesTitle' | translate }}</div>
            <p-table [value]="p.candidates" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'successionPlans.fields.employee' | translate }}</th>
                  <th>{{ 'successionPlans.fields.readiness' | translate }}</th>
                  <th>{{ 'successionPlans.fields.potential' | translate }}</th>
                  <th>{{ 'successionPlans.fields.retentionRisk' | translate }}</th>
                  <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-c>
                <tr>
                  <td>{{ c.employeeName }}</td>
                  <td>{{ readinessLevelLabel(c.readinessLevel) }}</td>
                  <td>{{ potentialRatingLabel(c.potentialRating) }}</td>
                  <td>{{ riskLevelLabel(c.retentionRisk) }}</td>
                  <td class="master-data-page__actions-col">
                    <gl-button variant="ghost" (pressed)="editCandidate(c)">{{ 'successionPlans.detail.editButton' | translate }}</gl-button>
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="privilege-detail__empty">{{ 'successionPlans.detail.noCandidates' | translate }}</td></tr>
              </ng-template>
            </p-table>

            @if (editingCandidate(); as ec) {
              <h3 class="master-data-page__card-title">{{ 'successionPlans.detail.editAssessmentTitle' | translate }} — {{ ec.employeeName }}</h3>
              <form [formGroup]="editForm" (ngSubmit)="saveCandidateAssessment(ec)" class="master-data-page__form">
                <div class="contract-form__row">
                  <label class="master-data-page__field" for="succession-readiness-level-2">
                    {{ 'successionPlans.fields.readiness' | translate }}
                    <p-select
                      inputId="succession-readiness-level-2"
                      formControlName="readinessLevel"
                      [options]="readinessLevels()"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                  <label class="master-data-page__field" for="succession-potential-rating-2">
                    {{ 'successionPlans.fields.potential' | translate }}
                    <p-select
                      inputId="succession-potential-rating-2"
                      formControlName="potentialRating"
                      [options]="potentialRatings()"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                </div>
                <label class="master-data-page__field" for="succession-retention-risk-2">
                  {{ 'successionPlans.fields.retentionRisk' | translate }}
                  <p-select
                    inputId="succession-retention-risk-2"
                    formControlName="retentionRisk"
                    [options]="riskLevels()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <gl-input [label]="'successionPlans.fields.developmentNeeds' | translate" formControlName="developmentNeeds" [placeholder]="'successionPlans.fields.optionalPlaceholder' | translate" />
                <div class="master-data-page__form-actions">
                  <gl-button variant="secondary" (pressed)="cancelEditCandidate()">{{ 'common.cancel' | translate }}</gl-button>
                  <gl-button [loading]="savingCandidateAssessment()" (pressed)="saveCandidateAssessment(ec)">{{ 'successionPlans.detail.saveAssessmentButton' | translate }}</gl-button>
                </div>
              </form>
            }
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
export class SuccessionPlanDetailPage {
  private readonly planService = inject(SuccessionPlanService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly riskLevels = computed(() => {
    this.translate.currentLang();
    return RISK_LEVELS.map((r) => ({ value: r.value, label: this.translate.instant(`successionPlans.riskLevels.${r.translationKey}`) }));
  });
  protected readonly readinessLevels = computed(() => {
    this.translate.currentLang();
    return READINESS_LEVELS.map((r) => ({ value: r.value, label: this.translate.instant(`successionPlans.readinessLevels.${r.translationKey}`) }));
  });
  protected readonly potentialRatings = computed(() => {
    this.translate.currentLang();
    return POTENTIAL_RATINGS.map((r) => ({ value: r.value, label: this.translate.instant(`successionPlans.potentialRatings.${r.translationKey}`) }));
  });

  protected readonly plan = signal<SuccessionPlan | null>(null);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly savingHolder = signal(false);
  protected readonly savingRisk = signal(false);
  protected readonly addingCandidate = signal(false);
  protected readonly editingCandidate = signal<SuccessionCandidate | null>(null);
  protected readonly savingCandidateAssessment = signal(false);

  protected currentHolderInput: string | null = null;
  protected riskInput = 1;
  protected riskNotesInput = '';

  protected readonly candidateForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    readinessLevel: [4],
    potentialRating: [1],
    retentionRisk: [1],
    developmentNeeds: [''],
  });

  protected readonly editForm = this.formBuilder.nonNullable.group({
    readinessLevel: [4],
    potentialRating: [1],
    retentionRisk: [1],
    developmentNeeds: [''],
  });

  private planId!: string;

  constructor() {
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
        readinessLevel: value.readinessLevel,
        potentialRating: value.potentialRating,
        retentionRisk: value.retentionRisk,
        developmentNeeds: value.developmentNeeds || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('successionPlans.toast.candidateAdded'));
          this.addingCandidate.set(false);
          this.candidateForm.reset({ readinessLevel: 4, potentialRating: 1, retentionRisk: 1 });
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
      readinessLevel: READINESS_LEVELS.find((r) => r.name === candidate.readinessLevel)?.value ?? 4,
      potentialRating: POTENTIAL_RATINGS.find((r) => r.name === candidate.potentialRating)?.value ?? 1,
      retentionRisk: RISK_LEVELS.find((r) => r.name === candidate.retentionRisk)?.value ?? 1,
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
        readinessLevel: value.readinessLevel,
        potentialRating: value.potentialRating,
        retentionRisk: value.retentionRisk,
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
