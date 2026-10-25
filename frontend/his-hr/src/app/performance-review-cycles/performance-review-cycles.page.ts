import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent, statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  imports: [
    AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent, ReactiveFormsModule, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'performanceReviewCycles.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'performanceReviewCycles.list.newCycle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" placeholder="e.g. 2026 Annual Cycle" />
              <div class="eval-page__row">
                <gl-input type="date" [label]="'performanceReviewCycles.list.startDate' | translate" formControlName="startDate" [required]="true" placeholder="YYYY-MM-DD" />
                <gl-input type="date" [label]="'performanceReviewCycles.list.endDate' | translate" formControlName="endDate" [required]="true" placeholder="YYYY-MM-DD" />
              </div>
              <div class="eval-page__row">
                <gl-input [label]="'performanceReviewCycles.goalsWeight' | translate" type="number" formControlName="goalsWeight" [required]="true" />
                <gl-input [label]="'performanceReviewCycles.competenciesWeight' | translate" type="number" formControlName="competenciesWeight" [required]="true" />
              </div>
              <div class="eval-page__row">
                <gl-input [label]="'performanceReviewCycles.behaviorWeight' | translate" type="number" formControlName="behaviorWeight" [required]="true" />
                <gl-input [label]="'performanceReviewCycles.attendanceWeight' | translate" type="number" formControlName="attendanceWeight" [required]="true" />
              </div>
              @if (form.errors?.['weightsSumTo100']) {
                <p class="master-data-page__empty">{{ 'performanceReviewCycles.weightsSumError' | translate }}</p>
              }
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'performanceReviewCycles.list.createCycle' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="cycles()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'performanceReviewCycles.list.sectionCycles' | translate"
              (rowClick)="select($event)"
            >
              <ng-template glCell="status" let-c>
                <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(c.status)">{{ cycleStatusLabels()[c.status] || c.status }}</span>
              </ng-template>
            </gl-data-table>

            @if (selectedCycle(); as sc) {
              <h3 class="master-data-page__card-title">{{ sc.name }}</h3>
              <div class="eval-page__actions">
                @if (sc.status === 'Draft') {
                  <gl-button [loading]="actionLoading()" (pressed)="activate(sc)">{{ 'common.activate' | translate }}</gl-button>
                }
                @if (sc.status === 'Active') {
                  <gl-button [loading]="actionLoading()" (pressed)="close(sc)">{{ 'performanceReviewCycles.list.close' | translate }}</gl-button>
                }
              </div>

              @if (sc.status === 'Draft') {
                <form [formGroup]="weightsForm" (ngSubmit)="saveWeights(sc)" class="master-data-page__form">
                  <div class="eval-page__row">
                    <gl-input [label]="'performanceReviewCycles.goalsWeight' | translate" type="number" formControlName="goalsWeight" [required]="true" />
                    <gl-input [label]="'performanceReviewCycles.competenciesWeight' | translate" type="number" formControlName="competenciesWeight" [required]="true" />
                  </div>
                  <div class="eval-page__row">
                    <gl-input [label]="'performanceReviewCycles.behaviorWeight' | translate" type="number" formControlName="behaviorWeight" [required]="true" />
                    <gl-input [label]="'performanceReviewCycles.attendanceWeight' | translate" type="number" formControlName="attendanceWeight" [required]="true" />
                  </div>
                  @if (weightsForm.errors?.['weightsSumTo100']) {
                    <p class="master-data-page__empty">{{ 'performanceReviewCycles.weightsSumError' | translate }}</p>
                  }
                  <div class="master-data-page__form-actions">
                    <gl-button [loading]="savingWeights()" [disabled]="weightsForm.invalid" (pressed)="saveWeights(sc)">{{ 'performanceReviewCycles.list.saveWeights' | translate }}</gl-button>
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
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly cycleStatusLabels = computed<Record<string, string>>(() => {
    this.translate.currentLang();
    return {
      Draft: this.translate.instant('performanceReviewCycles.statuses.draft'),
      Active: this.translate.instant('performanceReviewCycles.statuses.active'),
      Closed: this.translate.instant('performanceReviewCycles.statuses.closed'),
    };
  });

  protected readonly cycles = signal<PerformanceReviewCycle[]>([]);
  protected readonly selectedCycle = signal<PerformanceReviewCycle | null>(null);

  protected readonly columns = computed<DataTableColumn<PerformanceReviewCycle>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'name', header: this.translate.instant('common.name'), alwaysVisible: true, cell: (row) => row.name },
      { key: 'period', header: this.translate.instant('performanceReviewCycles.list.period'), cell: (row) => `${row.startDate} – ${row.endDate}` },
      {
        key: 'weights',
        header: this.translate.instant('performanceReviewCycles.list.weightsColumnHeader'),
        cell: (row) => `${row.goalsWeight} / ${row.competenciesWeight} / ${row.behaviorWeight} / ${row.attendanceWeight}`,
      },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });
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
        this.toastService.success(this.translate.instant('performanceReviewCycles.toast.created'));
        this.form.reset({ goalsWeight: 40, competenciesWeight: 30, behaviorWeight: 20, attendanceWeight: 10 });
        this.creating.set(false);
        this.loadCycles();
      },
      error: () => {
        this.toastService.error(this.translate.instant('performanceReviewCycles.toast.createFailed'));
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
        this.toastService.success(this.translate.instant('performanceReviewCycles.toast.weightsUpdated'));
        this.savingWeights.set(false);
        this.loadCycles();
      },
      error: () => {
        this.toastService.error(this.translate.instant('performanceReviewCycles.toast.updateWeightsFailed'));
        this.savingWeights.set(false);
      },
    });
  }

  protected activate(cycle: PerformanceReviewCycle): void {
    this.actionLoading.set(true);

    this.cycleService.activate(cycle.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('performanceReviewCycles.toast.activated'));
        this.actionLoading.set(false);
        this.selectedCycle.set(null);
        this.loadCycles();
      },
      error: () => {
        this.toastService.error(this.translate.instant('performanceReviewCycles.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  protected close(cycle: PerformanceReviewCycle): void {
    this.actionLoading.set(true);

    this.cycleService.close(cycle.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('performanceReviewCycles.toast.closed'));
        this.actionLoading.set(false);
        this.selectedCycle.set(null);
        this.loadCycles();
      },
      error: () => {
        this.toastService.error(this.translate.instant('performanceReviewCycles.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }

  private loadCycles(): void {
    this.cycleService.list(null).subscribe((page) => this.cycles.set([...page.items]));
  }
}
