import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { POTENTIAL_RATINGS, READINESS_LEVELS, RISK_LEVELS, SuccessionCandidate, SuccessionPlan } from './succession-plans.models';
import { SuccessionPlanService } from './succession-plans.service';

@Component({
  selector: 'his-hr-succession-plan-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (plan(); as p) {
        <div class="contract-form">
          <h1>{{ p.positionCode }}</h1>

          <div class="contract-form__status-bar">
            <span>
              Status: <strong>{{ p.isActive ? 'Active' : 'Inactive' }}</strong> &middot; Risk: <strong>{{ p.riskOfVacancy }}</strong>
            </span>
            <div class="contract-form__status-actions">
              @if (p.isActive) {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="deactivate()">Deactivate</gl-button>
              } @else {
                <gl-button [loading]="actionLoading()" (pressed)="activate()">Activate</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Current Holder</div>
            <div class="contract-form__row">
              <label class="master-data-page__field">
                Current Holder
                <select class="master-data-page__select" [(ngModel)]="currentHolderInput" [ngModelOptions]="{ standalone: true }">
                  <option [ngValue]="null">— (vacant)</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>
              <gl-button [loading]="savingHolder()" (pressed)="saveCurrentHolder()">Save Current Holder</gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Risk of Vacancy</div>
            <div class="contract-form__row">
              <label class="master-data-page__field">
                Risk Level
                <select class="master-data-page__select" [(ngModel)]="riskInput" [ngModelOptions]="{ standalone: true }">
                  @for (r of riskLevels; track r.value) {
                    <option [ngValue]="r.value">{{ r.label }}</option>
                  }
                </select>
              </label>
              <gl-input label="Notes" [(ngModel)]="riskNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
            </div>
            <div class="master-data-page__form-actions">
              <gl-button [loading]="savingRisk()" (pressed)="saveRisk()">Save Risk</gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Add Candidate</div>
            <form [formGroup]="candidateForm" (ngSubmit)="addCandidate(p)" class="master-data-page__form">
              <label class="master-data-page__field">
                Employee <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="employeeId">
                  <option [ngValue]="null">Select employee...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>
              <div class="contract-form__row">
                <label class="master-data-page__field">
                  Readiness
                  <select class="master-data-page__select" formControlName="readinessLevel">
                    @for (r of readinessLevels; track r.value) {
                      <option [ngValue]="r.value">{{ r.label }}</option>
                    }
                  </select>
                </label>
                <label class="master-data-page__field">
                  Potential
                  <select class="master-data-page__select" formControlName="potentialRating">
                    @for (r of potentialRatings; track r.value) {
                      <option [ngValue]="r.value">{{ r.label }}</option>
                    }
                  </select>
                </label>
              </div>
              <label class="master-data-page__field">
                Retention Risk
                <select class="master-data-page__select" formControlName="retentionRisk">
                  @for (r of riskLevels; track r.value) {
                    <option [ngValue]="r.value">{{ r.label }}</option>
                  }
                </select>
              </label>
              <gl-input label="Development Needs" formControlName="developmentNeeds" placeholder="optional" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="addingCandidate()" [disabled]="candidateForm.invalid" (pressed)="addCandidate(p)">Add Candidate</gl-button>
              </div>
            </form>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Candidates</div>
            @if (p.candidates.length === 0) {
              <p class="privilege-detail__empty">No candidates yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Readiness</th>
                      <th>Potential</th>
                      <th>Retention Risk</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (c of p.candidates; track c.id) {
                      <tr>
                        <td>{{ c.employeeName }}</td>
                        <td>{{ c.readinessLevel }}</td>
                        <td>{{ c.potentialRating }}</td>
                        <td>{{ c.retentionRisk }}</td>
                        <td class="master-data-page__actions-col">
                          <gl-button variant="ghost" (pressed)="editCandidate(c)">Edit</gl-button>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }

            @if (editingCandidate(); as ec) {
              <h3 class="master-data-page__card-title">Edit Assessment — {{ ec.employeeName }}</h3>
              <form [formGroup]="editForm" (ngSubmit)="saveCandidateAssessment(ec)" class="master-data-page__form">
                <div class="contract-form__row">
                  <label class="master-data-page__field">
                    Readiness
                    <select class="master-data-page__select" formControlName="readinessLevel">
                      @for (r of readinessLevels; track r.value) {
                        <option [ngValue]="r.value">{{ r.label }}</option>
                      }
                    </select>
                  </label>
                  <label class="master-data-page__field">
                    Potential
                    <select class="master-data-page__select" formControlName="potentialRating">
                      @for (r of potentialRatings; track r.value) {
                        <option [ngValue]="r.value">{{ r.label }}</option>
                      }
                    </select>
                  </label>
                </div>
                <label class="master-data-page__field">
                  Retention Risk
                  <select class="master-data-page__select" formControlName="retentionRisk">
                    @for (r of riskLevels; track r.value) {
                      <option [ngValue]="r.value">{{ r.label }}</option>
                    }
                  </select>
                </label>
                <gl-input label="Development Needs" formControlName="developmentNeeds" placeholder="optional" />
                <div class="master-data-page__form-actions">
                  <gl-button variant="secondary" (pressed)="cancelEditCandidate()">Cancel</gl-button>
                  <gl-button [loading]="savingCandidateAssessment()" (pressed)="saveCandidateAssessment(ec)">Save Assessment</gl-button>
                </div>
              </form>
            }
          </section>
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

  protected readonly riskLevels = RISK_LEVELS;
  protected readonly readinessLevels = READINESS_LEVELS;
  protected readonly potentialRatings = POTENTIAL_RATINGS;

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

  private load(): void {
    this.editingCandidate.set(null);

    this.planService.getById(this.planId).subscribe((plan) => {
      this.plan.set(plan);
      this.currentHolderInput = plan.currentHolderEmployeeId;
      this.riskInput = this.riskLevels.find((r) => r.name === plan.riskOfVacancy)?.value ?? 1;
      this.riskNotesInput = plan.notes ?? '';
    });
  }

  protected activate(): void {
    this.runAction(this.planService.activate(this.planId), 'Plan activated.');
  }

  protected deactivate(): void {
    this.runAction(this.planService.deactivate(this.planId), 'Plan deactivated.');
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
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected saveCurrentHolder(): void {
    this.savingHolder.set(true);

    this.planService.updateCurrentHolder(this.planId, this.currentHolderInput).subscribe({
      next: () => {
        this.toastService.success('Current holder updated.');
        this.savingHolder.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to update current holder.');
        this.savingHolder.set(false);
      },
    });
  }

  protected saveRisk(): void {
    this.savingRisk.set(true);

    this.planService.updateRisk(this.planId, this.riskInput, this.riskNotesInput || null).subscribe({
      next: () => {
        this.toastService.success('Risk updated.');
        this.savingRisk.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to update risk.');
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
          this.toastService.success('Candidate added.');
          this.addingCandidate.set(false);
          this.candidateForm.reset({ readinessLevel: 4, potentialRating: 1, retentionRisk: 1 });
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to add candidate.');
          this.addingCandidate.set(false);
        },
      });
  }

  protected editCandidate(candidate: SuccessionCandidate): void {
    this.editingCandidate.set(candidate);
    this.editForm.reset({
      readinessLevel: this.readinessLevels.find((r) => r.name === candidate.readinessLevel)?.value ?? 4,
      potentialRating: this.potentialRatings.find((r) => r.name === candidate.potentialRating)?.value ?? 1,
      retentionRisk: this.riskLevels.find((r) => r.name === candidate.retentionRisk)?.value ?? 1,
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
          this.toastService.success('Assessment updated.');
          this.savingCandidateAssessment.set(false);
          this.editingCandidate.set(null);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to update assessment.');
          this.savingCandidateAssessment.set(false);
        },
      });
  }
}
