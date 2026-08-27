import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { GoalProgressUpdate, PerformanceGoal } from './goals.models';
import { GoalService } from './goals.service';

@Component({
  selector: 'his-hr-goal-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (goal(); as g) {
        <div class="contract-form">
          <h1>{{ g.employeeName }} — {{ g.description }}</h1>

          <div class="contract-form__status-bar">
            <span>
              Status: <strong>{{ g.status }}</strong> &middot; Progress: <strong>{{ g.progressPercent }}%</strong>
            </span>
            <div class="contract-form__status-actions">
              @if (g.status === 'Draft') {
                <gl-button [loading]="actionLoading()" (pressed)="activate()">Activate</gl-button>
              }
              @if (g.status === 'Active') {
                <gl-button [loading]="actionLoading()" (pressed)="complete()">Complete</gl-button>
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="cancel()">Cancel</gl-button>
              }
            </div>
          </div>

          @if (g.status === 'Active') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Record Progress</div>
              <form [formGroup]="progressForm" (ngSubmit)="recordProgress()" class="master-data-page__form">
                <gl-input label="Progress Percent" type="number" formControlName="progressPercent" [required]="true" />
                <gl-input label="Evidence" formControlName="evidence" placeholder="optional" />
                <label class="master-data-page__field" for="goal-updated-by-id">
                  Updated By <span aria-hidden="true">*</span>
                  <p-select
                    inputId="goal-updated-by-id"
                    formControlName="updatedById"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    placeholder="Select employee..."
                    [filter]="true"
                    fluid
                  />
                </label>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="recordingProgress()" [disabled]="progressForm.invalid" (pressed)="recordProgress()">Record Progress</gl-button>
                </div>
              </form>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Ratings</div>
            <div class="contract-form__row">
              <gl-input label="Manager Rating" type="number" [(ngModel)]="managerRatingInput" [ngModelOptions]="{ standalone: true }" />
              <gl-button [loading]="savingManagerRating()" (pressed)="saveManagerRating()">Save Manager Rating</gl-button>
            </div>
            <div class="contract-form__row">
              <gl-input label="Employee Rating" type="number" [(ngModel)]="employeeRatingInput" [ngModelOptions]="{ standalone: true }" />
              <gl-button [loading]="savingEmployeeRating()" (pressed)="saveEmployeeRating()">Save Employee Rating</gl-button>
            </div>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Level: {{ g.level }} &middot; Weight: {{ g.weight }}</p>
            <p>Measurement: {{ g.measurement }} &middot; Target: {{ g.target }}@if (g.baseline) { &middot; Baseline: {{ g.baseline }} }</p>
            <p>Due: {{ g.dueDate }}</p>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Progress History</div>
            @if (progressUpdates().length === 0) {
              <p class="privilege-detail__empty">No progress updates yet.</p>
            } @else {
              <div class="privilege-detail__list">
                @for (p of progressUpdates(); track p.id) {
                  <div class="privilege-detail__item">
                    <span>
                      <strong>{{ p.progressPercent }}%</strong> by {{ p.updatedByName }} ({{ p.recordedAt.substring(0, 10) }})
                      @if (p.evidence) { — {{ p.evidence }} }
                    </span>
                  </div>
                }
              </div>
            }
          </section>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privilege-request-detail.page.scss',
})
export class GoalDetailPage {
  private readonly goalService = inject(GoalService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly goal = signal<PerformanceGoal | null>(null);
  protected readonly progressUpdates = signal<GoalProgressUpdate[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly recordingProgress = signal(false);
  protected readonly savingManagerRating = signal(false);
  protected readonly savingEmployeeRating = signal(false);

  protected managerRatingInput: number | null = null;
  protected employeeRatingInput: number | null = null;

  protected readonly progressForm = this.formBuilder.nonNullable.group({
    progressPercent: [0, Validators.required],
    evidence: [''],
    updatedById: [null as string | null, Validators.required],
  });

  private goalId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.goalId = id;
        this.load();
      }
    });
  }

  private load(): void {
    this.goalService.getById(this.goalId).subscribe((goal) => {
      this.goal.set(goal);
      this.managerRatingInput = goal.managerRating;
      this.employeeRatingInput = goal.employeeRating;
    });
    this.goalService.listProgress(this.goalId).subscribe((updates) => this.progressUpdates.set([...updates]));
  }

  protected activate(): void {
    this.runLifecycleAction(this.goalService.activate(this.goalId), 'Goal activated.');
  }

  protected complete(): void {
    this.runLifecycleAction(this.goalService.complete(this.goalId), 'Goal completed.');
  }

  protected cancel(): void {
    this.runLifecycleAction(this.goalService.cancel(this.goalId), 'Goal cancelled.');
  }

  protected recordProgress(): void {
    if (this.progressForm.invalid) {
      return;
    }

    const value = this.progressForm.getRawValue();

    if (!value.updatedById) {
      return;
    }

    this.recordingProgress.set(true);

    this.goalService.recordProgress(this.goalId, { progressPercent: value.progressPercent, evidence: value.evidence || null, updatedById: value.updatedById }).subscribe({
      next: () => {
        this.toastService.success('Progress recorded.');
        this.recordingProgress.set(false);
        this.progressForm.reset({ progressPercent: 0, updatedById: value.updatedById });
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to record progress.');
        this.recordingProgress.set(false);
      },
    });
  }

  protected saveManagerRating(): void {
    if (this.managerRatingInput === null) {
      return;
    }

    this.savingManagerRating.set(true);

    this.goalService.setManagerRating(this.goalId, this.managerRatingInput).subscribe({
      next: () => {
        this.toastService.success('Manager rating saved.');
        this.savingManagerRating.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to save manager rating.');
        this.savingManagerRating.set(false);
      },
    });
  }

  protected saveEmployeeRating(): void {
    if (this.employeeRatingInput === null) {
      return;
    }

    this.savingEmployeeRating.set(true);

    this.goalService.setEmployeeRating(this.goalId, this.employeeRatingInput).subscribe({
      next: () => {
        this.toastService.success('Employee rating saved.');
        this.savingEmployeeRating.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to save employee rating.');
        this.savingEmployeeRating.set(false);
      },
    });
  }

  private runLifecycleAction(request$: Observable<void>, successMessage: string): void {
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
}
