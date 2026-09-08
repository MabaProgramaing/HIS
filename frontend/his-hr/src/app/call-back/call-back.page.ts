import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CALL_BACK_STATUSES, CallBackEvent } from './call-back.models';
import { CallBackService } from './call-back.service';

@Component({
  selector: 'his-hr-call-back-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'callBack.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'callBack.form.title' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="call-back-employee">
                {{ 'callBack.form.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="call-back-employee"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'callBack.form.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="call-back-called-by">
                {{ 'callBack.calledBy' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="call-back-called-by"
                  formControlName="calledByEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'callBack.form.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <gl-input
                [label]="'callBack.form.callTime' | translate"
                type="text"
                [placeholder]="'callBack.dateTimePlaceholder' | translate"
                formControlName="callTime"
                [required]="true"
              />
              <gl-input [label]="'callBack.reason' | translate" formControlName="reason" [required]="true" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'callBack.form.submit' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'callBack.list.title' | translate }}</h2>

            @if (events().length === 0) {
              <p class="master-data-page__empty">{{ 'callBack.list.noResults' | translate }}</p>
            } @else {
              <div class="eval-page__list">
                @for (ev of events(); track ev.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(ev.id)">
                      <span>{{ ev.employeeName }}</span>
                      <span>{{ ev.callTime.substring(0, 16) }}</span>
                      <span>{{ ev.workedHours ?? '—' }}{{ 'callBack.list.hoursSuffix' | translate }}</span>
                      <span class="eval-page__status-badge" [class]="'eval-page__status-badge--' + badgeTone(ev.status)">{{ statusLabel(ev.status) }}</span>
                    </button>

                    @if (expandedId() === ev.id) {
                      <div class="eval-page__item-body">
                        <p>{{ 'callBack.reason' | translate }}: {{ ev.reason }}</p>
                        <p>{{ 'callBack.calledBy' | translate }}: {{ ev.calledByEmployeeName }}</p>
                        @if (ev.arrivalAt) {
                          <p>
                            {{ 'callBack.list.arrivalLabel' | translate }}: {{ ev.arrivalAt.substring(0, 16) }} —
                            {{ 'callBack.list.departureLabel' | translate }}: {{ ev.departureAt?.substring(0, 16) }}
                          </p>
                        }

                        @if (ev.status === 'Pending') {
                          @if (!ev.arrivalAt) {
                            <div class="eval-page__row">
                              <gl-input
                                [label]="'callBack.list.arrivalUtc' | translate"
                                type="text"
                                [placeholder]="'callBack.dateTimePlaceholder' | translate"
                                [(ngModel)]="arrivalAtInput"
                                [ngModelOptions]="{ standalone: true }"
                              />
                              <gl-input
                                [label]="'callBack.list.departureUtc' | translate"
                                type="text"
                                [placeholder]="'callBack.dateTimePlaceholder' | translate"
                                [(ngModel)]="departureAtInput"
                                [ngModelOptions]="{ standalone: true }"
                              />
                            </div>
                            <div class="eval-page__row">
                              <gl-input [label]="'callBack.list.workedHours' | translate" type="number" [(ngModel)]="workedHoursInput" [ngModelOptions]="{ standalone: true }" />
                              <gl-input [label]="'callBack.list.compensation' | translate" type="number" [(ngModel)]="compensationInput" [ngModelOptions]="{ standalone: true }" />
                            </div>
                            <div class="eval-page__actions">
                              <gl-button [disabled]="!arrivalAtInput || !departureAtInput || !workedHoursInput" (pressed)="recordAttendance(ev)">
                                {{ 'callBack.list.recordAttendance' | translate }}
                              </gl-button>
                            </div>
                          }

                          <div class="eval-page__actions">
                            <gl-button (pressed)="approve(ev)">{{ 'callBack.list.approve' | translate }}</gl-button>
                            <gl-button variant="danger" (pressed)="reject(ev)">{{ 'callBack.list.reject' | translate }}</gl-button>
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
  styleUrl: '../oppe/oppe.page.scss',
})
export class CallBackPage {
  private readonly callBackService = inject(CallBackService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly employees = signal<Employee[]>([]);
  protected readonly events = signal<CallBackEvent[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);

  protected arrivalAtInput = '';
  protected departureAtInput = '';
  protected workedHoursInput: number | null = null;
  protected compensationInput: number | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    calledByEmployeeId: [null as string | null, Validators.required],
    callTime: ['', Validators.required],
    reason: ['', Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadEvents();
  }

  protected statusLabel(status: string): string {
    const match = CALL_BACK_STATUSES.find((s) => s.name === status);
    return match ? this.translate.instant(`callBack.statuses.${match.translationKey}`) : status;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.calledByEmployeeId) {
      return;
    }

    this.creating.set(true);

    this.callBackService
      .create({ employeeId: value.employeeId, callTime: value.callTime, calledByEmployeeId: value.calledByEmployeeId, reason: value.reason }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('callBack.toast.created'));
          this.creating.set(false);
          this.form.reset();
          this.loadEvents();
        },
        error: () => {
          this.toastService.error(this.translate.instant('callBack.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected toggleExpanded(id: string): void {
    this.expandedId.set(this.expandedId() === id ? null : id);
    this.arrivalAtInput = '';
    this.departureAtInput = '';
    this.workedHoursInput = null;
    this.compensationInput = null;
  }

  protected recordAttendance(event: CallBackEvent): void {
    if (!this.arrivalAtInput || !this.departureAtInput || this.workedHoursInput === null) {
      return;
    }

    this.callBackService.recordAttendance(event.id, this.arrivalAtInput, this.departureAtInput, this.workedHoursInput, this.compensationInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('callBack.toast.attendanceRecorded'));
        this.loadEvents();
      },
      error: () => this.toastService.error(this.translate.instant('callBack.toast.attendanceFailed')),
    });
  }

  protected approve(event: CallBackEvent): void {
    this.callBackService.approve(event.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('callBack.toast.approved'));
        this.expandedId.set(null);
        this.loadEvents();
      },
      error: () => this.toastService.error(this.translate.instant('callBack.toast.approveFailed')),
    });
  }

  protected reject(event: CallBackEvent): void {
    this.callBackService.reject(event.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('callBack.toast.rejected'));
        this.expandedId.set(null);
        this.loadEvents();
      },
      error: () => this.toastService.error(this.translate.instant('callBack.toast.rejectFailed')),
    });
  }

  private loadEvents(): void {
    this.callBackService.list(null, null).subscribe((events) => this.events.set([...events]));
  }
}
