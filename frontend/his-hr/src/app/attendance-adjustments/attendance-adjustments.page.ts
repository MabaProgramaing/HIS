import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent,
  statusBadgeTone, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { ADJUSTMENT_TYPES, AttendanceAdjustmentRequest } from './attendance-adjustment.models';
import { AttendanceAdjustmentService } from './attendance-adjustment.service';

@Component({
  selector: 'his-hr-attendance-adjustments-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule,
    DataTableCellDirective, DataTableComponent, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'attendanceAdjustments.form.title' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="adjustment-employee">
                {{ 'attendanceAdjustments.form.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="adjustment-employee"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'attendanceAdjustments.form.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-input [label]="'attendanceAdjustments.form.attendanceDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="attendanceDate" [required]="true" />
              <label class="master-data-page__field" for="adjustment-type">
                {{ 'attendanceAdjustments.form.adjustmentType' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="adjustment-type"
                  formControlName="adjustmentType"
                  [options]="adjustmentTypes()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <gl-input
                [label]="'attendanceAdjustments.form.requestedCheckIn' | translate"
                type="text"
                [placeholder]="'attendanceAdjustments.form.requestedCheckInPlaceholder' | translate"
                formControlName="requestedCheckInAt"
              />
              <gl-input
                [label]="'attendanceAdjustments.form.requestedCheckOut' | translate"
                type="text"
                [placeholder]="'attendanceAdjustments.form.requestedCheckOutPlaceholder' | translate"
                formControlName="requestedCheckOutAt"
              />
              <gl-input [label]="'attendanceAdjustments.form.reason' | translate" formControlName="reason" [required]="true" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'attendanceAdjustments.form.createRequest' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="requests()"
              [columns]="columns()"
              [lazy]="false"
              [clickableRows]="true"
              [rowKey]="'id'"
              [title]="'attendanceAdjustments.list.requestsTitle' | translate"
              (rowClick)="open($event)"
            >
              <ng-template glCell="status" let-r>
                <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(r.status)">{{ statusLabel(r.status) }}</span>
              </ng-template>
            </gl-data-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class AttendanceAdjustmentsPage {
  private readonly adjustmentService = inject(AttendanceAdjustmentService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  private readonly statusTranslationKeys: Record<string, string> = { Pending: 'pending', Applied: 'applied', Rejected: 'rejected' };
  private readonly stageTranslationKeys: Record<string, string> = { ManagerReview: 'managerReview', HrReview: 'hrReview' };

  protected readonly adjustmentTypes = computed(() => {
    this.translate.currentLang();
    return ADJUSTMENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`attendanceAdjustments.types.${t.translationKey}`) }));
  });
  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly requests = signal<AttendanceAdjustmentRequest[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<AttendanceAdjustmentRequest>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('attendanceAdjustments.list.employee'), alwaysVisible: true, cell: (r) => r.employeeName },
      { key: 'date', header: this.translate.instant('attendanceAdjustments.list.date'), cell: (r) => r.attendanceDate },
      { key: 'type', header: this.translate.instant('common.type'), cell: (r) => this.adjustmentTypeLabel(r.adjustmentType) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'stage', header: this.translate.instant('attendanceAdjustments.list.stage'), cell: (r) => (r.currentStage ? this.stageLabel(r.currentStage) : '—') },
    ];
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    attendanceDate: ['', Validators.required],
    adjustmentType: [1, Validators.required],
    requestedCheckInAt: [null as string | null],
    requestedCheckOutAt: [null as string | null],
    reason: ['', Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadRequests();

    const params = this.route.snapshot.queryParamMap;
    const employeeId = params.get('employeeId');
    const attendanceDate = params.get('attendanceDate');

    if (employeeId && attendanceDate) {
      this.form.patchValue({ employeeId, attendanceDate });
    }
  }

  protected statusLabel(status: string): string {
    const key = this.statusTranslationKeys[status];
    return key ? this.translate.instant(`attendanceAdjustments.statuses.${key}`) : status;
  }

  protected stageLabel(stage: string): string {
    const key = this.stageTranslationKeys[stage];
    return key ? this.translate.instant(`attendanceAdjustments.stages.${key}`) : stage;
  }

  protected adjustmentTypeLabel(type: string): string {
    const found = ADJUSTMENT_TYPES.find((t) => t.name === type);
    return found ? this.translate.instant(`attendanceAdjustments.types.${found.translationKey}`) : type;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    if (!value.requestedCheckInAt && !value.requestedCheckOutAt) {
      this.toastService.error(this.translate.instant('attendanceAdjustments.toast.checkInOrOutRequired'));
      return;
    }

    this.creating.set(true);

    this.adjustmentService
      .create(
        {
          employeeId: value.employeeId,
          attendanceDate: value.attendanceDate,
          adjustmentType: value.adjustmentType,
          requestedCheckInAt: value.requestedCheckInAt,
          requestedCheckOutAt: value.requestedCheckOutAt,
          reason: value.reason,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success(this.translate.instant('attendanceAdjustments.toast.requestCreated'));
          this.creating.set(false);
          this.router.navigate(['/attendance-adjustments', result.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('attendanceAdjustments.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(request: AttendanceAdjustmentRequest): void {
    this.router.navigate(['/attendance-adjustments', request.id]);
  }

  private loadRequests(): void {
    this.adjustmentService.list(null, null, 1, 50).subscribe((page) => this.requests.set([...page.items]));
  }
}
