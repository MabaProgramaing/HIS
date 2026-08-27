import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { OPPE_RESULTS, OppeEvaluation } from './oppe.models';
import { OppeService } from './oppe.service';

@Component({
  selector: 'his-hr-oppe-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Ongoing Professional Practice Evaluation (OPPE)</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Evaluation</h2>

            <form [formGroup]="createForm" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="oppe-employee">
                Employee <span aria-hidden="true">*</span>
                <p-select
                  inputId="oppe-employee"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  placeholder="Select employee..."
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-input label="Period Start" type="date" placeholder="YYYY-MM-DD" formControlName="periodStart" [required]="true" />
              <gl-input label="Period End" type="date" placeholder="YYYY-MM-DD" formControlName="periodEnd" [required]="true" />
              <gl-input label="Metrics Summary" formControlName="metricsSummary" />
              <gl-input label="Notes" formControlName="notes" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="createForm.invalid" (pressed)="create()">Create Evaluation</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Evaluations</h2>

            @if (evaluations().length === 0) {
              <p class="master-data-page__empty">No OPPE evaluations yet.</p>
            } @else {
              <div class="eval-page__list">
                @for (evaluation of evaluations(); track evaluation.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(evaluation.id)">
                      <span>{{ evaluation.employeeName }}</span>
                      <span>{{ evaluation.periodStart }} – {{ evaluation.periodEnd }}</span>
                      <span>{{ evaluation.overallResult ?? '—' }}</span>
                      <span class="eval-page__status-badge">{{ evaluation.status }}</span>
                    </button>

                    @if (expandedId() === evaluation.id) {
                      <div class="eval-page__item-body">
                        @if (evaluation.metricsSummary) {
                          <p>{{ evaluation.metricsSummary }}</p>
                        }

                        @if (evaluation.status === 'InProgress') {
                          <div class="eval-page__row">
                            <gl-input label="Update Metrics Summary" [(ngModel)]="metricsInput" [ngModelOptions]="{ standalone: true }" />
                            <gl-input label="Notes" [(ngModel)]="notesInput" [ngModelOptions]="{ standalone: true }" />
                          </div>
                          <div class="eval-page__actions">
                            <gl-button variant="secondary" (pressed)="updateMetrics(evaluation)">Update Metrics</gl-button>
                          </div>

                          <div class="eval-page__row">
                            <label class="master-data-page__field" for="oppe-reviewer">
                              Reviewer
                              <p-select
                                inputId="oppe-reviewer"
                                [(ngModel)]="reviewerIdInput"
                                [ngModelOptions]="{ standalone: true }"
                                [options]="employees()"
                                optionLabel="fullName"
                                optionValue="id"
                                placeholder="Select reviewer..."
                                [filter]="true"
                                fluid
                              />
                            </label>
                            <label class="master-data-page__field" for="oppe-overall-result">
                              Overall Result
                              <p-select
                                inputId="oppe-overall-result"
                                [(ngModel)]="overallResultInput"
                                [ngModelOptions]="{ standalone: true }"
                                [options]="results"
                                optionLabel="label"
                                optionValue="value"
                                fluid
                              />
                            </label>
                          </div>
                          <div class="eval-page__actions">
                            <gl-button [disabled]="!reviewerIdInput" (pressed)="complete(evaluation)">Complete Evaluation</gl-button>
                          </div>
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
  styleUrl: './oppe.page.scss',
})
export class OppePage {
  private readonly oppeService = inject(OppeService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly results = [...OPPE_RESULTS];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly evaluations = signal<OppeEvaluation[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);

  protected metricsInput = '';
  protected notesInput = '';
  protected reviewerIdInput: string | null = null;
  protected overallResultInput = 1;

  protected readonly createForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    periodStart: ['', Validators.required],
    periodEnd: ['', Validators.required],
    metricsSummary: [null as string | null],
    notes: [null as string | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.load();
  }

  protected toggleExpanded(id: string): void {
    this.expandedId.set(this.expandedId() === id ? null : id);
    this.metricsInput = '';
    this.notesInput = '';
    this.reviewerIdInput = null;
    this.overallResultInput = 1;
  }

  protected create(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.creating.set(true);

    this.oppeService.create(value.employeeId, value.periodStart, value.periodEnd, value.metricsSummary, value.notes, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('OPPE evaluation created.');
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

  protected updateMetrics(evaluation: OppeEvaluation): void {
    this.oppeService.updateMetrics(evaluation.id, this.metricsInput || null, this.notesInput || null).subscribe({
      next: () => {
        this.toastService.success('Metrics updated.');
        this.load();
      },
      error: () => this.toastService.error('Failed to update metrics.'),
    });
  }

  protected complete(evaluation: OppeEvaluation): void {
    if (!this.reviewerIdInput) {
      return;
    }

    this.oppeService.complete(evaluation.id, this.reviewerIdInput, this.overallResultInput).subscribe({
      next: () => {
        this.toastService.success('Evaluation completed.');
        this.expandedId.set(null);
        this.load();
      },
      error: () => this.toastService.error('Failed to complete evaluation.'),
    });
  }

  private load(): void {
    this.oppeService.list(null, 1, 50).subscribe((page) => this.evaluations.set([...page.items]));
  }
}
