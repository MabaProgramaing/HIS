import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { PerformanceReviewCycle } from './performance-review-cycles.models';
import { PerformanceReviewCycleService } from './performance-review-cycles.service';

function weightsSumTo100(group: { value: { goalsWeight: number; competenciesWeight: number; behaviorWeight: number; attendanceWeight: number } }) {
  const { goalsWeight, competenciesWeight, behaviorWeight, attendanceWeight } = group.value;
  const sum = (goalsWeight ?? 0) + (competenciesWeight ?? 0) + (behaviorWeight ?? 0) + (attendanceWeight ?? 0);
  return Math.abs(sum - 100) < 0.001 ? null : { weightsSumTo100: true };
}

@Component({
  selector: 'his-hr-performance-review-cycles-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Performance Review Cycles</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Review Cycle</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <gl-input label="Name" formControlName="name" [required]="true" placeholder="e.g. 2026 Annual Cycle" />
              <div class="eval-page__row">
                <gl-input type="date" label="Start Date" formControlName="startDate" [required]="true" placeholder="YYYY-MM-DD" />
                <gl-input type="date" label="End Date" formControlName="endDate" [required]="true" placeholder="YYYY-MM-DD" />
              </div>
              <div class="eval-page__row">
                <gl-input label="Goals Weight" type="number" formControlName="goalsWeight" [required]="true" />
                <gl-input label="Competencies Weight" type="number" formControlName="competenciesWeight" [required]="true" />
              </div>
              <div class="eval-page__row">
                <gl-input label="Behavior Weight" type="number" formControlName="behaviorWeight" [required]="true" />
                <gl-input label="Attendance Weight" type="number" formControlName="attendanceWeight" [required]="true" />
              </div>
              @if (form.errors?.['weightsSumTo100']) {
                <p class="master-data-page__empty">The four weights must sum to exactly 100.</p>
              }
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Cycle</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Cycles</h2>

            @if (cycles().length === 0) {
              <p class="master-data-page__empty">No review cycles yet.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Name</th>
                      <th>Period</th>
                      <th>Weights (G/C/B/A)</th>
                      <th>Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (c of cycles(); track c.id) {
                      <tr (click)="select(c)" class="master-data-page__row">
                        <td>{{ c.name }}</td>
                        <td>{{ c.startDate }} – {{ c.endDate }}</td>
                        <td>{{ c.goalsWeight }} / {{ c.competenciesWeight }} / {{ c.behaviorWeight }} / {{ c.attendanceWeight }}</td>
                        <td>{{ c.status }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }

            @if (selectedCycle(); as sc) {
              <h3 class="master-data-page__card-title">{{ sc.name }}</h3>
              <div class="eval-page__actions">
                @if (sc.status === 'Draft') {
                  <gl-button [loading]="actionLoading()" (pressed)="activate(sc)">Activate</gl-button>
                }
                @if (sc.status === 'Active') {
                  <gl-button [loading]="actionLoading()" (pressed)="close(sc)">Close</gl-button>
                }
              </div>

              @if (sc.status === 'Draft') {
                <form [formGroup]="weightsForm" (ngSubmit)="saveWeights(sc)" class="master-data-page__form">
                  <div class="eval-page__row">
                    <gl-input label="Goals Weight" type="number" formControlName="goalsWeight" [required]="true" />
                    <gl-input label="Competencies Weight" type="number" formControlName="competenciesWeight" [required]="true" />
                  </div>
                  <div class="eval-page__row">
                    <gl-input label="Behavior Weight" type="number" formControlName="behaviorWeight" [required]="true" />
                    <gl-input label="Attendance Weight" type="number" formControlName="attendanceWeight" [required]="true" />
                  </div>
                  @if (weightsForm.errors?.['weightsSumTo100']) {
                    <p class="master-data-page__empty">The four weights must sum to exactly 100.</p>
                  }
                  <div class="master-data-page__form-actions">
                    <gl-button [loading]="savingWeights()" [disabled]="weightsForm.invalid" (pressed)="saveWeights(sc)">Save Weights</gl-button>
                  </div>
                </form>
              }
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class PerformanceReviewCyclesPage {
  private readonly cycleService = inject(PerformanceReviewCycleService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly cycles = signal<PerformanceReviewCycle[]>([]);
  protected readonly selectedCycle = signal<PerformanceReviewCycle | null>(null);
  protected readonly creating = signal(false);
  protected readonly actionLoading = signal(false);
  protected readonly savingWeights = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group(
    {
      name: ['', Validators.required],
      startDate: ['', Validators.required],
      endDate: ['', Validators.required],
      goalsWeight: [40, Validators.required],
      competenciesWeight: [30, Validators.required],
      behaviorWeight: [20, Validators.required],
      attendanceWeight: [10, Validators.required],
    },
    { validators: weightsSumTo100 },
  );

  protected readonly weightsForm = this.formBuilder.nonNullable.group(
    {
      goalsWeight: [40, Validators.required],
      competenciesWeight: [30, Validators.required],
      behaviorWeight: [20, Validators.required],
      attendanceWeight: [10, Validators.required],
    },
    { validators: weightsSumTo100 },
  );

  constructor() {
    this.loadCycles();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.cycleService.create(value, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Review cycle created.');
        this.form.reset({ goalsWeight: 40, competenciesWeight: 30, behaviorWeight: 20, attendanceWeight: 10 });
        this.creating.set(false);
        this.loadCycles();
      },
      error: () => {
        this.toastService.error('Failed to create review cycle.');
        this.creating.set(false);
      },
    });
  }

  protected select(cycle: PerformanceReviewCycle): void {
    this.selectedCycle.set(cycle);
    this.weightsForm.reset({
      goalsWeight: cycle.goalsWeight,
      competenciesWeight: cycle.competenciesWeight,
      behaviorWeight: cycle.behaviorWeight,
      attendanceWeight: cycle.attendanceWeight,
    });
  }

  protected saveWeights(cycle: PerformanceReviewCycle): void {
    if (this.weightsForm.invalid) {
      return;
    }

    this.savingWeights.set(true);

    this.cycleService.updateWeights(cycle.id, this.weightsForm.getRawValue()).subscribe({
      next: () => {
        this.toastService.success('Weights updated.');
        this.savingWeights.set(false);
        this.loadCycles();
      },
      error: () => {
        this.toastService.error('Failed to update weights.');
        this.savingWeights.set(false);
      },
    });
  }

  protected activate(cycle: PerformanceReviewCycle): void {
    this.actionLoading.set(true);

    this.cycleService.activate(cycle.id).subscribe({
      next: () => {
        this.toastService.success('Cycle activated.');
        this.actionLoading.set(false);
        this.selectedCycle.set(null);
        this.loadCycles();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected close(cycle: PerformanceReviewCycle): void {
    this.actionLoading.set(true);

    this.cycleService.close(cycle.id).subscribe({
      next: () => {
        this.toastService.success('Cycle closed.');
        this.actionLoading.set(false);
        this.selectedCycle.set(null);
        this.loadCycles();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }

  private loadCycles(): void {
    this.cycleService.list(null).subscribe((page) => this.cycles.set([...page.items]));
  }
}
