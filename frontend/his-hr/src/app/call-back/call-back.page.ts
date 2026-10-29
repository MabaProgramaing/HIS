import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { CALL_BACK_STATUSES, CallBackEvent } from './call-back.models';
import { CallBackService } from './call-back.service';

@Component({
  selector: 'his-hr-call-back-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, AppShellLayoutComponent, ButtonComponent, InputComponent, DynamicFormComponent, FormsModule, HrNavComponent, TranslatePipe],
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

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'callBack.form.submit' | translate }}</gl-button>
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
                      <span><bdi>{{ ev.callTime | date: 'yyyy-MM-dd HH:mm' }}</bdi></span>
                      <span>{{ ev.workedHours ?? '—' }}{{ 'callBack.list.hoursSuffix' | translate }}</span>
                      <span class="eval-page__status-badge" [class]="'eval-page__status-badge--' + badgeTone(ev.status)">{{ statusLabel(ev.status) }}</span>
                    </button>

                    @if (expandedId() === ev.id) {
                      <div class="eval-page__item-body">
                        <p>{{ 'callBack.reason' | translate }}: {{ ev.reason }}</p>
                        <p>{{ 'callBack.calledBy' | translate }}: {{ ev.calledByEmployeeName }}</p>
                        @if (ev.arrivalAt) {
                          <p>
                            {{ 'callBack.list.arrivalLabel' | translate }}: <bdi>{{ ev.arrivalAt | date: 'yyyy-MM-dd HH:mm' }}</bdi> —
                            {{ 'callBack.list.departureLabel' | translate }}: <bdi>{{ ev.departureAt | date: 'yyyy-MM-dd HH:mm' }}</bdi>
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
  private readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly events = signal<CallBackEvent[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);

  protected arrivalAtInput = '';
  protected departureAtInput = '';
  protected workedHoursInput: number | null = null;
  protected compensationInput: number | null = null;

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'calledByEmployeeId', fieldType: 'select', required: true },
    { key: 'callTime', fieldType: 'text', required: true },
    { key: 'reason', fieldType: 'textarea', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'call-back', fields: CallBackPage.FIELDS });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'call-back',
      fields: [
        { ...CallBackPage.FIELDS[0], label: this.translate.instant('callBack.form.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('callBack.form.selectEmployee') } },
        { ...CallBackPage.FIELDS[1], label: this.translate.instant('callBack.calledBy'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('callBack.form.selectEmployee') } },
        { ...CallBackPage.FIELDS[2], label: this.translate.instant('callBack.form.callTime'), props: { placeholder: this.translate.instant('callBack.dateTimePlaceholder') } },
        { ...CallBackPage.FIELDS[3], label: this.translate.instant('callBack.reason') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
