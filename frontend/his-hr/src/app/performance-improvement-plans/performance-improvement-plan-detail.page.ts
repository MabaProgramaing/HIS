import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PipObjective, PerformanceImprovementPlan } from './performance-improvement-plans.models';
import { PerformanceImprovementPlanService } from './performance-improvement-plans.service';

const OPEN_OUTCOMES = ['InProgress', 'Extended'];

@Component({
  selector: 'his-hr-performance-improvement-plan-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (plan(); as p) {
        <div class="contract-form">
          <h1>{{ p.employeeName }} — Improvement Plan</h1>

          <div class="contract-form__status-bar">
            <span>Outcome: <strong>{{ p.outcome }}</strong></span>
            <div class="contract-form__status-actions">
              @if (isOpen(p)) {
                <gl-button [loading]="actionLoading()" [disabled]="!newEndDateInput" (pressed)="extend(p)">Extend</gl-button>
                <gl-button [loading]="actionLoading()" (pressed)="closeSuccessful(p)">Close Successful</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="closeUnsuccessful(p)">Close Unsuccessful</gl-button>
              }
            </div>
          </div>

          @if (isOpen(p)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Extend / Close</div>
              <div class="contract-form__row">
                <gl-input type="date" label="New End Date (for Extend)" [(ngModel)]="newEndDateInput" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                <gl-input label="Closure Notes (for Close)" [(ngModel)]="closureNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
              </div>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Manager: {{ p.managerName }}@if (p.hrRepresentativeName) { &middot; HR Rep: {{ p.hrRepresentativeName }} }</p>
            <p>Issue: {{ p.issue }}</p>
            <p>Expected Improvement: {{ p.expectedImprovement }}</p>
            @if (p.supportProvided) { <p>Support Provided: {{ p.supportProvided }}</p> }
            <p>Period: {{ p.startDate }} – {{ p.endDate }}</p>
            @if (p.closureNotes) { <p>Closure Notes: {{ p.closureNotes }}</p> }
          </section>

          @if (isOpen(p)) {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Add Objective</div>
              <form [formGroup]="objectiveForm" (ngSubmit)="addObjective(p)" class="master-data-page__form">
                <div class="contract-form__row">
                  <gl-input label="Description" formControlName="description" [required]="true" />
                  <gl-input type="date" label="Target Date" formControlName="targetDate" [required]="true" placeholder="YYYY-MM-DD" />
                </div>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingObjective()" [disabled]="objectiveForm.invalid" (pressed)="addObjective(p)">Add Objective</gl-button>
                </div>
              </form>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Objectives</div>
            @if (p.objectives.length === 0) {
              <p class="privilege-detail__empty">No objectives yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Description</th>
                      <th>Target Date</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (o of p.objectives; track o.id) {
                      <tr>
                        <td>{{ o.description }}</td>
                        <td>{{ o.targetDate }}</td>
                        <td>{{ o.status }}</td>
                        <td class="master-data-page__actions-col">
                          @if (o.status === 'Open' && isOpen(p)) {
                            <gl-button variant="ghost" [loading]="completingObjectiveId() === o.id" (pressed)="completeObjective(o)">Complete</gl-button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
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
  private readonly formBuilder = inject(FormBuilder);

  protected readonly plan = signal<PerformanceImprovementPlan | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly addingObjective = signal(false);
  protected readonly completingObjectiveId = signal<string | null>(null);

  protected newEndDateInput = '';
  protected closureNotesInput = '';

  protected readonly objectiveForm = this.formBuilder.nonNullable.group({
    description: ['', Validators.required],
    targetDate: ['', Validators.required],
  });

  private planId!: string;

  constructor() {
    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.planId = id;
        this.load();
      }
    });
  }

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
        this.toastService.success('Plan extended.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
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
        this.toastService.success(successful ? 'Plan closed as successful.' : 'Plan closed as unsuccessful.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid right now — an objective may still be open.');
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
        this.toastService.success('Objective added.');
        this.addingObjective.set(false);
        this.objectiveForm.reset();
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to add objective.');
        this.addingObjective.set(false);
      },
    });
  }

  protected completeObjective(objective: PipObjective): void {
    this.completingObjectiveId.set(objective.id);

    this.planService.completeObjective(objective.id).subscribe({
      next: () => {
        this.toastService.success('Objective completed.');
        this.completingObjectiveId.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to complete objective.');
        this.completingObjectiveId.set(null);
      },
    });
  }
}
