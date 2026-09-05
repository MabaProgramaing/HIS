import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { OnCallActivation, OnCallAssignment, ON_CALL_TYPES } from './on-call.models';
import { OnCallService } from './on-call.service';

@Component({
  selector: 'his-hr-on-call-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'onCall.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'onCall.form.title' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="on-call-employee">
                {{ 'onCall.form.employee' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="on-call-employee"
                  formControlName="employeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'onCall.form.selectEmployee' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="on-call-facility">
                {{ 'common.facility' | translate }}
                <p-select
                  inputId="on-call-facility"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [ngModel]="selectedFacilityId()"
                  (ngModelChange)="onFacilityChange($event)"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'onCall.form.selectFacility' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="on-call-org-unit">
                {{ 'onCall.form.orgUnit' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="on-call-org-unit"
                  formControlName="orgUnitId"
                  [options]="orgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'onCall.form.selectOrgUnit' | translate"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="on-call-type">
                {{ 'common.type' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="on-call-type"
                  formControlName="type"
                  [options]="types()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <gl-input
                [label]="'onCall.form.scheduledStart' | translate"
                type="text"
                [placeholder]="'onCall.dateTimePlaceholder' | translate"
                formControlName="scheduledStart"
                [required]="true"
              />
              <gl-input
                [label]="'onCall.form.scheduledEnd' | translate"
                type="text"
                [placeholder]="'onCall.dateTimePlaceholder' | translate"
                formControlName="scheduledEnd"
                [required]="true"
              />
              <gl-input
                [label]="'onCall.form.priority' | translate"
                type="number"
                formControlName="priority"
                [required]="true"
              />
              <label class="master-data-page__field" for="on-call-backup">
                {{ 'onCall.form.backupEmployee' | translate }}
                <p-select
                  inputId="on-call-backup"
                  formControlName="backupEmployeeId"
                  [options]="employees()"
                  optionLabel="fullName"
                  optionValue="id"
                  [placeholder]="'onCall.form.selectBackupEmployee' | translate"
                  [showClear]="true"
                  [filter]="true"
                  fluid
                />
              </label>
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'onCall.form.submit' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'onCall.list.title' | translate }}</h2>

            <div class="eval-page__row">
              <gl-input
                [label]="'onCall.list.from' | translate"
                type="date"
                [placeholder]="'onCall.datePlaceholder' | translate"
                [(ngModel)]="dateFromFilter"
                [ngModelOptions]="{ standalone: true }"
              />
              <gl-input
                [label]="'onCall.list.to' | translate"
                type="date"
                [placeholder]="'onCall.datePlaceholder' | translate"
                [(ngModel)]="dateToFilter"
                [ngModelOptions]="{ standalone: true }"
              />
            </div>
            <div class="master-data-page__form-actions">
              <gl-button variant="secondary" (pressed)="loadAssignments()">{{ 'onCall.list.applyFilter' | translate }}</gl-button>
            </div>

            @if (assignments().length === 0) {
              <p class="master-data-page__empty">{{ 'onCall.list.noResults' | translate }}</p>
            } @else {
              <div class="eval-page__list">
                @for (a of assignments(); track a.id) {
                  <div class="eval-page__item">
                    <button type="button" class="eval-page__item-header" (click)="toggleExpanded(a)">
                      <span>{{ a.employeeName }} ({{ 'onCall.form.priority' | translate }} {{ a.priority }})</span>
                      <span>{{ onCallTypeLabel(a.type) }} — {{ a.orgUnitName }}</span>
                      <span>{{ a.scheduledStart.substring(0, 16) }} – {{ a.scheduledEnd.substring(11, 16) }}</span>
                      <span>{{ a.backupEmployeeName ? ('onCall.list.backup' | translate) + ': ' + a.backupEmployeeName : '' }}</span>
                    </button>

                    @if (expandedId() === a.id) {
                      <div class="eval-page__item-body">
                        @if (activations().length === 0) {
                          <p class="master-data-page__empty">{{ 'onCall.list.noActivations' | translate }}</p>
                        } @else {
                          @for (act of activations(); track act.id) {
                            <p>
                              {{ 'onCall.list.call' | translate }}: {{ act.callTime.substring(0, 16) }} ·
                              {{ 'onCall.list.response' | translate }}: {{ act.responseTime ? act.responseTime.substring(11, 16) : '—' }} ·
                              {{ 'onCall.list.arrival' | translate }}: {{ act.arrivalTime ? act.arrivalTime.substring(11, 16) : '—' }} ·
                              {{ 'onCall.list.duration' | translate }}: {{ act.workDurationMinutes ?? '—' }}{{ 'onCall.list.minutesSuffix' | translate }} ·
                              {{ 'onCall.list.allowance' | translate }}: {{ act.allowance ?? '—' }}
                            </p>
                          }
                        }

                        <div class="eval-page__row">
                          <gl-input
                            [label]="'onCall.list.callTimeUtc' | translate"
                            type="text"
                            [placeholder]="'onCall.dateTimePlaceholder' | translate"
                            [(ngModel)]="newCallTimeInput"
                            [ngModelOptions]="{ standalone: true }"
                          />
                        </div>
                        <div class="eval-page__actions">
                          <gl-button [disabled]="!newCallTimeInput" (pressed)="recordCall(a)">{{ 'onCall.list.recordCall' | translate }}</gl-button>
                        </div>

                        @if (activations().length > 0) {
                          <div class="eval-page__row">
                            <gl-input
                              [label]="'onCall.list.responseTimeUtc' | translate"
                              type="text"
                              [placeholder]="'onCall.dateTimePlaceholder' | translate"
                              [(ngModel)]="responseTimeInput"
                              [ngModelOptions]="{ standalone: true }"
                            />
                          </div>
                          <div class="eval-page__actions">
                            <gl-button variant="secondary" [disabled]="!responseTimeInput" (pressed)="recordResponse()">
                              {{ 'onCall.list.recordResponse' | translate }}
                            </gl-button>
                          </div>

                          <div class="eval-page__row">
                            <gl-input
                              [label]="'onCall.list.arrivalTimeUtc' | translate"
                              type="text"
                              [placeholder]="'onCall.dateTimePlaceholder' | translate"
                              [(ngModel)]="arrivalTimeInput"
                              [ngModelOptions]="{ standalone: true }"
                            />
                            <gl-input
                              [label]="'onCall.list.workDurationMinutes' | translate"
                              type="number"
                              [(ngModel)]="workDurationInput"
                              [ngModelOptions]="{ standalone: true }"
                            />
                          </div>
                          <gl-input [label]="'onCall.list.allowance' | translate" type="number" [(ngModel)]="allowanceInput" [ngModelOptions]="{ standalone: true }" />
                          <div class="eval-page__actions">
                            <gl-button [disabled]="!arrivalTimeInput" (pressed)="recordArrival()">{{ 'onCall.list.recordArrival' | translate }}</gl-button>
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
export class OnCallPage {
  private readonly onCallService = inject(OnCallService);
  private readonly employeeService = inject(EmployeeService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly types = computed(() => {
    this.translate.currentLang();
    return ON_CALL_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`onCall.types.${t.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly selectedFacilityId = signal<string | null>(null);
  protected readonly assignments = signal<OnCallAssignment[]>([]);
  protected readonly activations = signal<OnCallActivation[]>([]);
  protected readonly creating = signal(false);
  protected readonly expandedId = signal<string | null>(null);

  protected dateFromFilter: string;
  protected dateToFilter: string;

  protected newCallTimeInput = '';
  protected responseTimeInput = '';
  protected arrivalTimeInput = '';
  protected workDurationInput: number | null = null;
  protected allowanceInput: number | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    orgUnitId: [null as string | null, Validators.required],
    type: [1, Validators.required],
    scheduledStart: ['', Validators.required],
    scheduledEnd: ['', Validators.required],
    priority: [1, [Validators.required, Validators.min(1)]],
    backupEmployeeId: [null as string | null],
  });

  constructor() {
    const today = new Date();
    const thirtyDaysAhead = new Date(today);
    thirtyDaysAhead.setDate(today.getDate() + 30);

    this.dateFromFilter = today.toISOString().substring(0, 10);
    this.dateToFilter = thirtyDaysAhead.toISOString().substring(0, 10);

    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadAssignments();
  }

  protected onCallTypeLabel(typeName: string): string {
    const type = ON_CALL_TYPES.find((t) => t.name === typeName);
    return type ? this.translate.instant(`onCall.types.${type.translationKey}`) : typeName;
  }

  protected onFacilityChange(facilityId: string | null | undefined): void {
    facilityId = facilityId ?? null;
    this.selectedFacilityId.set(facilityId);
    this.form.controls.orgUnitId.setValue(null);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    } else {
      this.orgUnits.set([]);
    }
  }

  protected loadAssignments(): void {
    this.onCallService.listAssignments(null, null, this.dateFromFilter, this.dateToFilter).subscribe((assignments) => this.assignments.set([...assignments]));
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId || !value.orgUnitId) {
      return;
    }

    this.creating.set(true);

    this.onCallService
      .createAssignment(
        {
          employeeId: value.employeeId,
          orgUnitId: value.orgUnitId,
          type: value.type,
          scheduledStart: value.scheduledStart,
          scheduledEnd: value.scheduledEnd,
          priority: value.priority,
          backupEmployeeId: value.backupEmployeeId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('onCall.toast.created'));
          this.creating.set(false);
          this.form.reset({ type: 1, priority: 1 });
          this.loadAssignments();
        },
        error: () => {
          this.toastService.error(this.translate.instant('onCall.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected toggleExpanded(assignment: OnCallAssignment): void {
    this.expandedId.set(this.expandedId() === assignment.id ? null : assignment.id);
    this.resetActivationInputs();

    if (this.expandedId()) {
      this.onCallService.listActivations(assignment.id).subscribe((activations) => this.activations.set([...activations]));
    } else {
      this.activations.set([]);
    }
  }

  protected recordCall(assignment: OnCallAssignment): void {
    if (!this.newCallTimeInput) {
      return;
    }

    this.onCallService.createActivation(assignment.id, this.newCallTimeInput, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('onCall.toast.callRecorded'));
        this.newCallTimeInput = '';
        this.onCallService.listActivations(assignment.id).subscribe((activations) => this.activations.set([...activations]));
      },
      error: () => this.toastService.error(this.translate.instant('onCall.toast.callFailed')),
    });
  }

  protected recordResponse(): void {
    const activation = this.activations()[this.activations().length - 1];

    if (!activation || !this.responseTimeInput) {
      return;
    }

    this.onCallService.recordResponse(activation.id, this.responseTimeInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('onCall.toast.responseRecorded'));
        this.responseTimeInput = '';
        this.onCallService.listActivations(activation.onCallAssignmentId).subscribe((activations) => this.activations.set([...activations]));
      },
      error: () => this.toastService.error(this.translate.instant('onCall.toast.responseFailed')),
    });
  }

  protected recordArrival(): void {
    const activation = this.activations()[this.activations().length - 1];

    if (!activation || !this.arrivalTimeInput) {
      return;
    }

    this.onCallService.recordArrival(activation.id, this.arrivalTimeInput, this.workDurationInput, this.allowanceInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('onCall.toast.arrivalRecorded'));
        this.arrivalTimeInput = '';
        this.workDurationInput = null;
        this.allowanceInput = null;
        this.onCallService.listActivations(activation.onCallAssignmentId).subscribe((activations) => this.activations.set([...activations]));
      },
      error: () => this.toastService.error(this.translate.instant('onCall.toast.arrivalFailed')),
    });
  }

  private resetActivationInputs(): void {
    this.newCallTimeInput = '';
    this.responseTimeInput = '';
    this.arrivalTimeInput = '';
    this.workDurationInput = null;
    this.allowanceInput = null;
  }
}
