import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, InputComponent, SkeletonComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CALIBRATION_SESSION_STATUSES, CalibrationAdjustment, CalibrationSession } from './calibration-sessions.models';
import { CalibrationSessionService } from './calibration-sessions.service';

@Component({
  selector: 'his-hr-calibration-session-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DataTableComponent,
    InputComponent,
    SkeletonComponent,
    ReactiveFormsModule,
    SelectModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (session(); as s) {
        <div class="contract-form">
          <h1>{{ s.name }}</h1>

          <div class="contract-form__status-bar">
            <span>{{ 'common.status' | translate }}: <strong>{{ statusKey(s.status) | translate }}</strong></span>
            <div class="contract-form__status-actions">
              @if (s.status === 'Open') {
                <gl-button [loading]="actionLoading()" (pressed)="close()">{{ 'calibrationSessions.detail.close' | translate }}</gl-button>
              }
            </div>
          </div>

          @if (s.status === 'Open') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">{{ 'calibrationSessions.detail.addAdjustment' | translate }}</div>
              <form [formGroup]="adjustmentForm" (ngSubmit)="addAdjustment()" class="master-data-page__form">
                <gl-input
                  [label]="'calibrationSessions.detail.performanceReviewId' | translate"
                  formControlName="performanceReviewId"
                  [required]="true"
                  [placeholder]="'calibrationSessions.detail.performanceReviewIdPlaceholder' | translate"
                />
                <gl-input
                  [label]="'calibrationSessions.detail.adjustedScore' | translate"
                  type="number"
                  formControlName="adjustedScore"
                  [required]="true"
                />
                <gl-input [label]="'calibrationSessions.detail.reason' | translate" formControlName="reason" [required]="true" />
                <label class="master-data-page__field" for="calibration-adjusted-by-id">
                  {{ 'calibrationSessions.detail.adjustedBy' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="calibration-adjusted-by-id"
                    formControlName="adjustedById"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    [placeholder]="'calibrationSessions.detail.selectEmployee' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingAdjustment()" [disabled]="adjustmentForm.invalid" (pressed)="addAdjustment()">
                    {{ 'calibrationSessions.detail.addAdjustment' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'calibrationSessions.detail.details' | translate }}</div>
            <p>{{ 'calibrationSessions.detail.cycle' | translate }}: {{ s.cycleName }}</p>
            <p>{{ 'calibrationSessions.detail.calibrator' | translate }}: {{ s.calibratorName }}</p>
            <p>
              {{ 'calibrationSessions.detail.opened' | translate }}: {{ s.openedAt.substring(0, 10) }}
              @if (s.closedAt) { &middot; {{ 'calibrationSessions.detail.closed' | translate }}: {{ s.closedAt.substring(0, 10) }} }
            </p>
          </section>

          <section class="contract-form__card">
            <gl-data-table
              [items]="adjustments()"
              [columns]="adjustmentColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'calibrationSessions.detail.adjustments' | translate"
            />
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
export class CalibrationSessionDetailPage {
  private readonly sessionService = inject(CalibrationSessionService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly session = signal<CalibrationSession | null>(null);
  protected readonly adjustments = signal<CalibrationAdjustment[]>([]);

  protected readonly adjustmentColumns = computed<DataTableColumn<CalibrationAdjustment>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'performanceReviewId', header: this.translate.instant('calibrationSessions.detail.columnReviewId'), alwaysVisible: true, cell: (row) => row.performanceReviewId },
      { key: 'originalScore', header: this.translate.instant('calibrationSessions.detail.columnOriginal'), cell: (row) => row.originalScore.toString() },
      { key: 'adjustedScore', header: this.translate.instant('calibrationSessions.detail.columnAdjusted'), cell: (row) => row.adjustedScore.toString() },
      { key: 'reason', header: this.translate.instant('calibrationSessions.detail.reason'), cell: (row) => row.reason },
      { key: 'adjustedBy', header: this.translate.instant('calibrationSessions.detail.adjustedBy'), cell: (row) => row.adjustedByName },
    ];
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actionLoading = signal(false);
  protected readonly addingAdjustment = signal(false);

  protected readonly adjustmentForm = this.formBuilder.nonNullable.group({
    performanceReviewId: ['', Validators.required],
    adjustedScore: [0, Validators.required],
    reason: ['', Validators.required],
    adjustedById: [null as string | null, Validators.required],
  });

  private sessionId!: string;

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');

      if (id) {
        this.sessionId = id;
        this.load();
      }
    });
  }

  protected statusKey(status: string): string {
    const match = CALIBRATION_SESSION_STATUSES.find((s) => s.name === status);
    return match ? `calibrationSessions.statuses.${match.translationKey}` : status;
  }

  private load(): void {
    this.sessionService.getById(this.sessionId).subscribe((session) => this.session.set(session));
    this.sessionService.listAdjustments(this.sessionId).subscribe((adjustments) => this.adjustments.set([...adjustments]));
  }

  protected close(): void {
    this.actionLoading.set(true);

    this.sessionService.close(this.sessionId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('calibrationSessions.toast.closed'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('calibrationSessions.toast.invalidAction'));
        this.actionLoading.set(false);
      },
    });
  }

  protected addAdjustment(): void {
    if (this.adjustmentForm.invalid) {
      return;
    }

    const value = this.adjustmentForm.getRawValue();

    if (!value.adjustedById) {
      return;
    }

    this.addingAdjustment.set(true);

    this.sessionService
      .recordAdjustment(this.sessionId, {
        performanceReviewId: value.performanceReviewId,
        adjustedScore: value.adjustedScore,
        reason: value.reason,
        adjustedById: value.adjustedById,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('calibrationSessions.toast.adjustmentRecorded'));
          this.addingAdjustment.set(false);
          this.adjustmentForm.reset({ adjustedScore: 0 });
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('calibrationSessions.toast.adjustmentFailed'));
          this.addingAdjustment.set(false);
        },
      });
  }
}
