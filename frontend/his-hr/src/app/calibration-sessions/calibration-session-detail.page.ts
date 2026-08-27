import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CalibrationAdjustment, CalibrationSession } from './calibration-sessions.models';
import { CalibrationSessionService } from './calibration-sessions.service';

@Component({
  selector: 'his-hr-calibration-session-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (session(); as s) {
        <div class="contract-form">
          <h1>{{ s.name }}</h1>

          <div class="contract-form__status-bar">
            <span>Status: <strong>{{ s.status }}</strong></span>
            <div class="contract-form__status-actions">
              @if (s.status === 'Open') {
                <gl-button [loading]="actionLoading()" (pressed)="close()">Close</gl-button>
              }
            </div>
          </div>

          @if (s.status === 'Open') {
            <section class="contract-form__card">
              <div class="contract-form__section-title">Add Adjustment</div>
              <form [formGroup]="adjustmentForm" (ngSubmit)="addAdjustment()" class="master-data-page__form">
                <gl-input label="Performance Review ID" formControlName="performanceReviewId" [required]="true" placeholder="GUID" />
                <gl-input label="Adjusted Score" type="number" formControlName="adjustedScore" [required]="true" />
                <gl-input label="Reason" formControlName="reason" [required]="true" />
                <label class="master-data-page__field" for="calibration-adjusted-by-id">
                  Adjusted By <span aria-hidden="true">*</span>
                  <p-select
                    inputId="calibration-adjusted-by-id"
                    formControlName="adjustedById"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    placeholder="Select employee..."
                    [filter]="true"
                    fluid
                  />
                </label>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="addingAdjustment()" [disabled]="adjustmentForm.invalid" (pressed)="addAdjustment()">Add Adjustment</gl-button>
                </div>
              </form>
            </section>
          }

          <section class="contract-form__card">
            <div class="contract-form__section-title">Details</div>
            <p>Cycle: {{ s.cycleName }}</p>
            <p>Calibrator: {{ s.calibratorName }}</p>
            <p>Opened: {{ s.openedAt.substring(0, 10) }}@if (s.closedAt) { &middot; Closed: {{ s.closedAt.substring(0, 10) }} }</p>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Adjustments</div>
            <p-table [value]="adjustments()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Review ID</th>
                  <th>Original</th>
                  <th>Adjusted</th>
                  <th>Reason</th>
                  <th>Adjusted By</th>
                </tr>
              </ng-template>
              <ng-template #body let-a>
                <tr>
                  <td>{{ a.performanceReviewId }}</td>
                  <td>{{ a.originalScore }}</td>
                  <td>{{ a.adjustedScore }}</td>
                  <td>{{ a.reason }}</td>
                  <td>{{ a.adjustedByName }}</td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="5" class="privilege-detail__empty">No adjustments recorded yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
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

  protected readonly session = signal<CalibrationSession | null>(null);
  protected readonly adjustments = signal<CalibrationAdjustment[]>([]);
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

  private load(): void {
    this.sessionService.getById(this.sessionId).subscribe((session) => this.session.set(session));
    this.sessionService.listAdjustments(this.sessionId).subscribe((adjustments) => this.adjustments.set([...adjustments]));
  }

  protected close(): void {
    this.actionLoading.set(true);

    this.sessionService.close(this.sessionId).subscribe({
      next: () => {
        this.toastService.success('Calibration session closed.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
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
          this.toastService.success('Adjustment recorded.');
          this.addingAdjustment.set(false);
          this.adjustmentForm.reset({ adjustedScore: 0 });
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to record adjustment. The review may not be Submitted yet.');
          this.addingAdjustment.set(false);
        },
      });
  }
}
