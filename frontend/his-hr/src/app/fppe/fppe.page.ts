import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { FPPE_FINAL_DECISIONS, FPPE_REASONS, FppeEvaluation } from './fppe.models';
import { FppeService } from './fppe.service';

@Component({
  selector: 'his-hr-fppe-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Focused Professional Practice Evaluation (FPPE)</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Evaluation</h2>

            <form [formGroup]="createForm" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="fppe-employee">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="fppe-employee"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="fppe-reason">
                Reason <span aria-hidden="true">*</span>
                <p-select
                  inputId="fppe-reason"
                  formControlName="reason"
                  [options]="reasons"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="fppe-reviewer">
                Reviewer <span aria-hidden="true">*</span>
                <p-select
                  inputId="fppe-reviewer"
                  formControlName="reviewerId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select reviewer..."
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-input label="Period Start" type="text" placeholder="YYYY-MM-DD" formControlName="periodStart" [required]="true" />
              <gl-input label="Period End" type="text" placeholder="YYYY-MM-DD" formControlName="periodEnd" [required]="true" />
              <gl-input label="Required Cases" type="number" formControlName="requiredCases" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="createForm.invalid" (pressed)="create()">Create Evaluation</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Evaluations</h2>

            @if (evaluations().length === 0) {
              <p class="master-data-page__empty">No FPPE evaluations yet.</p>
            } @else {
              <div class="eval-page__list">
                @for (evaluation of evaluations(); track evaluation.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(evaluation.id)">
                      <span>{{ evaluation.employeeName }}</span>
                      <span>{{ evaluation.reason }}</span>
                      <span>{{ evaluation.casesReviewed }}/{{ evaluation.requiredCases ?? '?' }} cases</span>
                      <span class="eval-page__status-badge">{{ evaluation.status === 'Completed' ? evaluation.finalDecision : evaluation.status }}</span>
                    </button>

                    @if (expandedId() === evaluation.id) {
                      <div class="eval-page__item-body">
                        @if (evaluation.status === 'InProgress') {
                          <div class="eval-page__row">
                            <gl-input label="Cases Reviewed" type="number" [(ngModel)]="casesReviewedInput" [ngModelOptions]="{ standalone: true }" />
                            <gl-input label="Results" [(ngModel)]="resultsInput" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <gl-input label="Conditions" [(ngModel)]="conditionsInput" [ngModelOptions]="{ standalone: true }" />
                          <div class="eval-page__actions">
                            <gl-button variant="secondary" (pressed)="recordProgress(evaluation)">Record Progress</gl-button>
                          </div>

                          <label class="master-data-page__field" for="fppe-final-decision">
                            Final Decision
                            <p-select
                              inputId="fppe-final-decision"
                              [(ngModel)]="finalDecisionInput"
                              [ngModelOptions]="{ standalone: true }"
                              [options]="finalDecisions"
                              optionLabel="label"
                              optionValue="value"
                              fluid
                            />
                          </label>
                          <div class="eval-page__actions">
                            <gl-button (pressed)="complete(evaluation)">Complete Evaluation</gl-button>
                          </div>
                        } @else {
                          @if (evaluation.results) {
                            <p>Results: {{ evaluation.results }}</p>
                          }
                          @if (evaluation.conditions) {
                            <p>Conditions: {{ evaluation.conditions }}</p>
                          }
                        }
                      </div>
                    }
                  </div>
                }
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../oppe/oppe.page.scss',
})
export class FppePage {
  private readonly fppeService = inject(FppeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly reasons = [...FPPE_REASONS];
  protected readonly finalDecisions = [...FPPE_FINAL_DECISIONS];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly evaluations = signal<FppeEvaluation[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);

  protected casesReviewedInput = 0;
  protected resultsInput = '';
  protected conditionsInput = '';
  protected finalDecisionInput = 2;

  protected readonly createForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    reason: [1, Validators.required],
    reviewerId: [null as string | null, Validators.required],
    periodStart: ['', Validators.required],
    periodEnd: ['', Validators.required],
    requiredCases: [null as number | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.load();
  }

  protected toggleExpanded(id: string): void {
    this.expandedId.set(this.expandedId() === id ? null : id);
    this.casesReviewedInput = 0;
    this.resultsInput = '';
    this.conditionsInput = '';
    this.finalDecisionInput = 2;
  }

  protected create(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (!value.employeeId || !value.reviewerId) {
      return;
    }

    this.creating.set(true);

    this.fppeService
      .create(
        {
          employeeId: value.employeeId,
          reason: value.reason,
          relatedPrivilegeRequestId: null,
          periodStart: value.periodStart,
          periodEnd: value.periodEnd,
          reviewerId: value.reviewerId,
          requiredCases: value.requiredCases,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('FPPE evaluation created.');
          this.creating.set(false);
          this.createForm.reset();
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to create evaluation.');
          this.creating.set(false);
        },
      });
  }

  protected recordProgress(evaluation: FppeEvaluation): void {
    this.fppeService.recordProgress(evaluation.id, this.casesReviewedInput, this.resultsInput || null, this.conditionsInput || null).subscribe({
      next: () => {
        this.toastService.success('Progress recorded.');
        this.load();
      },
      error: () => this.toastService.error('Failed to record progress.'),
    });
  }

  protected complete(evaluation: FppeEvaluation): void {
    this.fppeService.complete(evaluation.id, this.finalDecisionInput, null).subscribe({
      next: () => {
        this.toastService.success('Evaluation completed.');
        this.expandedId.set(null);
        this.load();
      },
      error: () => this.toastService.error('Failed to complete evaluation.'),
    });
  }

  private load(): void {
    this.fppeService.list(null, 1, 50).subscribe((page) => this.evaluations.set([...page.items]));
  }
}
