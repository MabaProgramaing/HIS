import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService, localDateKey } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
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
  imports: [DatePipe, AppShellLayoutComponent, ButtonComponent, InputComponent, DynamicFormComponent, FormsModule, SelectModule, HrNavComponent, TranslatePipe],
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

            <form (ngSubmit)="create()" class="master-data-page__form">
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

              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'onCall.form.submit' | translate }}</gl-button>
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
                      <span><bdi>{{ a.scheduledStart | date: 'yyyy-MM-dd HH:mm' }} – {{ a.scheduledEnd | date: 'HH:mm' }}</bdi></span>
                      <span>{{ a.backupEmployeeName ? ('onCall.list.backup' | translate) + ': ' + a.backupEmployeeName : '' }}</span>
                    </button>

                    @if (expandedId() === a.id) {
                      <div class="eval-page__item-body">
                        @if (activations().length === 0) {
                          <p class="master-data-page__empty">{{ 'onCall.list.noActivations' | translate }}</p>
                        } @else {
                          @for (act of activations(); track act.id) {
                            <p>
                              {{ 'onCall.list.call' | translate }}: <bdi>{{ act.callTime | date: 'yyyy-MM-dd HH:mm' }}</bdi> ·
                              {{ 'onCall.list.response' | translate }}: {{ act.responseTime ? (act.responseTime | date: 'HH:mm') : '—' }} ·
                              {{ 'onCall.list.arrival' | translate }}: {{ act.arrivalTime ? (act.arrivalTime | date: 'HH:mm') : '—' }} ·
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
  private readonly translate = inject(TranslateService);

  protected readonly types = computed(() => {
    this.translate.currentLang();
    return ON_CALL_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`onCall.types.${t.translationKey}`) }));
  });
  protected readonly typeFieldOptions = computed<readonly FieldOption[]>(() => this.types().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly orgUnitFieldOptions = computed<readonly FieldOption[]>(() => this.orgUnits().map((u) => ({ id: u.id, label: u.name })));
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

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'orgUnitId', fieldType: 'select', required: true },
    { key: 'type', fieldType: 'select', required: true },
    { key: 'scheduledStart', fieldType: 'text', required: true },
    { key: 'scheduledEnd', fieldType: 'text', required: true },
    { key: 'priority', fieldType: 'number', required: true, validators: [Validators.min(1)] },
    { key: 'backupEmployeeId', fieldType: 'select' },
  ];

  protected readonly form = buildFormGroup({ id: 'on-call-assignment', fields: OnCallPage.FIELDS }, { type: '1', priority: 1 });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'on-call-assignment',
      fields: [
        { ...OnCallPage.FIELDS[0], label: this.translate.instant('onCall.form.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('onCall.form.selectEmployee') } },
        { ...OnCallPage.FIELDS[1], label: this.translate.instant('onCall.form.orgUnit'), props: { options: this.orgUnitFieldOptions(), placeholder: this.translate.instant('onCall.form.selectOrgUnit') } },
        { ...OnCallPage.FIELDS[2], label: this.translate.instant('common.type'), props: { options: this.typeFieldOptions() } },
        { ...OnCallPage.FIELDS[3], label: this.translate.instant('onCall.form.scheduledStart'), props: { placeholder: this.translate.instant('onCall.dateTimePlaceholder') } },
        { ...OnCallPage.FIELDS[4], label: this.translate.instant('onCall.form.scheduledEnd'), props: { placeholder: this.translate.instant('onCall.dateTimePlaceholder') } },
        { ...OnCallPage.FIELDS[5], label: this.translate.instant('onCall.form.priority') },
        { ...OnCallPage.FIELDS[6], label: this.translate.instant('onCall.form.backupEmployee'), props: { options: this.employeeFieldOptions(), filter: true, showClear: true, placeholder: this.translate.instant('onCall.form.selectBackupEmployee') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    const today = new Date();
    const thirtyDaysAhead = new Date(today);
    thirtyDaysAhead.setDate(today.getDate() + 30);

    this.dateFromFilter = localDateKey(today);
    this.dateToFilter = localDateKey(thirtyDaysAhead);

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
    this.form.controls['orgUnitId'].setValue(null);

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
          type: Number(value.type),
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
          this.form.reset({ type: '1', priority: 1 });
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
