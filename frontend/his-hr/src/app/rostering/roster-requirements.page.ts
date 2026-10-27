import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { Job } from '../jobs/job.models';
import { JobService } from '../jobs/job.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Shift } from '../shifts/shift.models';
import { ShiftService } from '../shifts/shift.service';
import { RosterRequirement, WEEKDAYS } from './roster.models';
import { RosterRequirementService } from './roster.service';
import { SchedulingPolicy } from './scheduling-policy.models';
import { SchedulingPolicyService } from './scheduling-policy.service';
import { WorkCalendar } from './work-calendar.models';
import { WorkCalendarService } from './work-calendar.service';

/** `WEEKDAYS[].value` matches System.DayOfWeek (Sunday = 0); index maps positionally to `rostering.days.*`. */
const DAY_TRANSLATION_KEYS = ['sunday', 'monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday'];

type RosterRequirementsTab = 'requirements' | 'policies' | 'calendar';

@Component({
  selector: 'his-hr-roster-requirements-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DynamicFormComponent,
    FormsModule,
    CheckboxModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'rostering.requirements.title' | translate }}</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'requirements'"
            [attr.aria-selected]="activeTab() === 'requirements'"
            (click)="activeTab.set('requirements')"
          >
            <i class="pi pi-list-check" aria-hidden="true"></i>
            {{ 'rostering.requirements.tabs.requirements' | translate }}
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'policies'"
            [attr.aria-selected]="activeTab() === 'policies'"
            (click)="activeTab.set('policies')"
          >
            <i class="pi pi-book" aria-hidden="true"></i>
            {{ 'rostering.requirements.tabs.policies' | translate }}
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'calendar'"
            [attr.aria-selected]="activeTab() === 'calendar'"
            (click)="activeTab.set('calendar')"
          >
            <i class="pi pi-calendar" aria-hidden="true"></i>
            {{ 'rostering.requirements.tabs.calendar' | translate }}
          </button>
        </div>

        @if (activeTab() === 'requirements') {
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'rostering.requirements.newTitle' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="requirement-facility">
                {{ 'common.facility' | translate }}
                <p-select
                  inputId="requirement-facility"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [ngModel]="selectedFacilityId()"
                  (ngModelChange)="onFacilityChange($event)"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'rostering.requirements.selectFacilityPlaceholder' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>

              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'rostering.requirements.addButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="requirements()"
              [columns]="requirementColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'rostering.requirements.listTitle' | translate"
              [showFiltersButton]="true"
              [activeFilterSummary]="requirementFilterSummary()"
              (clearFilters)="showInactive.set(false); loadRequirements()"
              [rowActions]="requirementRowActions()"
            >
              <ng-template glFilters>
                <label class="master-data-page__toggle" for="requirements-show-inactive">
                  <p-checkbox
                    inputId="requirements-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactive()"
                    (onChange)="toggleShowInactive()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </ng-template>
              <ng-template glCell="status" let-r>
                <p-tag [severity]="r.isActive ? 'success' : 'secondary'" [value]="(r.isActive ? 'common.active' : 'common.inactive') | translate" />
              </ng-template>
            </gl-data-table>
          </section>
        </div>
        }

        @if (activeTab() === 'policies') {
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">
              {{ (editingPolicyId() ? 'rostering.policies.editTitle' : 'rostering.policies.newTitle') | translate }}
            </h2>

            <form (ngSubmit)="savePolicy()" class="master-data-page__form">
              <pf-dynamic-form [definition]="policyFormDefinition()" [form]="policyForm" />

              <div class="master-data-page__form-actions">
                @if (editingPolicyId()) {
                  <gl-button type="button" variant="secondary" (pressed)="cancelEditPolicy()">{{ 'common.cancel' | translate }}</gl-button>
                }
                <gl-button [loading]="savingPolicy()" [disabled]="!policyFormState.valid()" (pressed)="savePolicy()">
                  {{ (editingPolicyId() ? 'rostering.policies.reviseButton' : 'common.create') | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'rostering.policies.listTitle' | translate }}</h2>
              <label class="master-data-page__toggle">
                <input type="checkbox" [checked]="showInactivePolicies()" (change)="toggleShowInactivePolicies()" />
                {{ 'common.showInactive' | translate }}
              </label>
            </div>

            @if (policies().length === 0) {
              <p class="master-data-page__empty">{{ 'rostering.policies.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'common.facility' | translate }}</th>
                      <th>{{ 'rostering.policies.columnMinimumRestHours' | translate }}</th>
                      <th>{{ 'rostering.policies.columnMaxConsecutiveDays' | translate }}</th>
                      <th>{{ 'rostering.policies.effectiveFrom' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (policy of policies(); track policy.id) {
                      <tr (click)="editPolicy(policy)" class="master-data-page__row">
                        <td>{{ policy.facilityName ?? ('rostering.policies.allFacilities' | translate) }}</td>
                        <td>{{ policy.minimumRestHours }}</td>
                        <td>{{ policy.maxConsecutiveDays }}</td>
                        <td>{{ policy.effectiveFrom }}</td>
                        <td>{{ (policy.isActive ? 'common.active' : 'common.inactive') | translate }}</td>
                        <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                          <gl-button variant="ghost" (pressed)="togglePolicyActive(policy)">
                            {{ (policy.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                          </gl-button>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        </div>
        }

        @if (activeTab() === 'calendar') {
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">
              {{ (editingCalendarId() ? 'rostering.workCalendar.editTitle' : 'rostering.workCalendar.newTitle') | translate }}
            </h2>

            <form (ngSubmit)="saveCalendar()" class="master-data-page__form">
              <pf-dynamic-form [definition]="calendarFormDefinition()" [form]="calendarForm" />

              <div class="master-data-page__form-actions">
                @if (editingCalendarId()) {
                  <gl-button type="button" variant="secondary" (pressed)="cancelEditCalendar()">{{ 'common.cancel' | translate }}</gl-button>
                }
                <gl-button [loading]="savingCalendar()" [disabled]="!calendarFormState.valid()" (pressed)="saveCalendar()">
                  {{ (editingCalendarId() ? 'rostering.policies.reviseButton' : 'common.create') | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'rostering.workCalendar.listTitle' | translate }}</h2>
              <label class="master-data-page__toggle">
                <input type="checkbox" [checked]="showInactiveCalendars()" (change)="toggleShowInactiveCalendars()" />
                {{ 'common.showInactive' | translate }}
              </label>
            </div>

            @if (calendars().length === 0) {
              <p class="master-data-page__empty">{{ 'rostering.workCalendar.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'common.facility' | translate }}</th>
                      <th>{{ 'rostering.workCalendar.weekendDay1' | translate }}</th>
                      <th>{{ 'rostering.workCalendar.weekendDay2' | translate }}</th>
                      <th>{{ 'rostering.policies.effectiveFrom' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (calendar of calendars(); track calendar.id) {
                      <tr (click)="editCalendar(calendar)" class="master-data-page__row">
                        <td>{{ calendar.facilityName ?? ('rostering.workCalendar.allFacilities' | translate) }}</td>
                        <td>{{ dayLabel(calendar.weekendDay1) }}</td>
                        <td>{{ calendar.weekendDay2 ? dayLabel(calendar.weekendDay2) : '—' }}</td>
                        <td>{{ calendar.effectiveFrom }}</td>
                        <td>{{ (calendar.isActive ? 'common.active' : 'common.inactive') | translate }}</td>
                        <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                          <gl-button variant="ghost" (pressed)="toggleCalendarActive(calendar)">
                            {{ (calendar.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                          </gl-button>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrls: ['../privileges/privileges.page.scss', '../multi-hospital-settings/multi-hospital-settings.page.scss'],
})
export class RosterRequirementsPage {
  private readonly requirementService = inject(RosterRequirementService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly shiftService = inject(ShiftService);
  private readonly jobService = inject(JobService);
  private readonly schedulingPolicyService = inject(SchedulingPolicyService);
  private readonly workCalendarService = inject(WorkCalendarService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<RosterRequirementsTab>('requirements');

  protected readonly policies = signal<SchedulingPolicy[]>([]);
  protected readonly showInactivePolicies = signal(false);
  protected readonly savingPolicy = signal(false);
  protected readonly editingPolicyId = signal<string | null>(null);

  private static readonly POLICY_FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select' },
    { key: 'minimumRestHours', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'maxConsecutiveDays', fieldType: 'number', required: true, validators: [Validators.min(1)] },
    { key: 'effectiveFrom', fieldType: 'date', required: true },
  ];

  protected readonly policyForm = buildFormGroup({ id: 'scheduling-policy', fields: RosterRequirementsPage.POLICY_FIELDS }, { minimumRestHours: 11, maxConsecutiveDays: 6 });
  protected readonly policyFormState = trackFormInstanceState(this.policyForm);

  protected readonly policyFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'scheduling-policy',
      fields: [
        { ...RosterRequirementsPage.POLICY_FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), showClear: true, placeholder: this.translate.instant('rostering.policies.allFacilitiesGlobal') } },
        { ...RosterRequirementsPage.POLICY_FIELDS[1], label: this.translate.instant('rostering.policies.minimumRestHours'), props: { placeholder: 'e.g. 11' } },
        { ...RosterRequirementsPage.POLICY_FIELDS[2], label: this.translate.instant('rostering.policies.maxConsecutiveDays'), props: { placeholder: 'e.g. 6' } },
        { ...RosterRequirementsPage.POLICY_FIELDS[3], label: this.translate.instant('rostering.policies.effectiveFrom') },
      ],
    };
  });

  protected readonly calendars = signal<WorkCalendar[]>([]);
  protected readonly showInactiveCalendars = signal(false);
  protected readonly savingCalendar = signal(false);
  protected readonly editingCalendarId = signal<string | null>(null);

  private static readonly CALENDAR_FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select' },
    { key: 'weekendDay1', fieldType: 'select', required: true },
    { key: 'weekendDay2', fieldType: 'select' },
    { key: 'effectiveFrom', fieldType: 'date', required: true },
  ];

  protected readonly calendarForm = buildFormGroup({ id: 'work-calendar', fields: RosterRequirementsPage.CALENDAR_FIELDS }, { weekendDay1: '5', weekendDay2: '6' });
  protected readonly calendarFormState = trackFormInstanceState(this.calendarForm);

  protected readonly calendarFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'work-calendar',
      fields: [
        { ...RosterRequirementsPage.CALENDAR_FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), showClear: true, placeholder: this.translate.instant('rostering.workCalendar.allFacilitiesGlobal') } },
        { ...RosterRequirementsPage.CALENDAR_FIELDS[1], label: this.translate.instant('rostering.workCalendar.weekendDay1'), props: { options: this.weekdayFieldOptions() } },
        { ...RosterRequirementsPage.CALENDAR_FIELDS[2], label: this.translate.instant('rostering.workCalendar.weekendDay2'), props: { options: this.weekdayFieldOptions(), showClear: true, placeholder: this.translate.instant('rostering.workCalendar.noSecondDay') } },
        { ...RosterRequirementsPage.CALENDAR_FIELDS[3], label: this.translate.instant('rostering.policies.effectiveFrom') },
      ],
    };
  });

  protected readonly weekdays = computed(() => {
    this.translate.currentLang();
    return WEEKDAYS.map((d) => ({ value: d.value, label: this.translate.instant(`rostering.days.${DAY_TRANSLATION_KEYS[d.value]}`) }));
  });
  protected readonly weekdayFieldOptions = computed<readonly FieldOption[]>(() => this.weekdays().map((d) => ({ id: String(d.value), label: d.label })));
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly selectedFacilityId = signal<string | null>(null);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly orgUnitFieldOptions = computed<readonly FieldOption[]>(() => this.orgUnits().map((u) => ({ id: u.id, label: u.name })));
  protected readonly shifts = signal<Shift[]>([]);
  protected readonly shiftOptions = computed(() => this.shifts().map((s) => ({ label: `${s.code} — ${s.name}`, value: s.id })));
  protected readonly shiftFieldOptions = computed<readonly FieldOption[]>(() => this.shifts().map((s) => ({ id: s.id, label: `${s.code} — ${s.name}` })));
  protected readonly jobs = signal<Job[]>([]);
  protected readonly jobFieldOptions = computed<readonly FieldOption[]>(() => this.jobs().map((j) => ({ id: j.id, label: j.name })));
  protected readonly requirements = signal<RosterRequirement[]>([]);

  protected readonly requirementColumns = computed<DataTableColumn<RosterRequirement>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'orgUnit', header: this.translate.instant('rostering.requirements.orgUnit'), alwaysVisible: true, cell: (row) => row.orgUnitName },
      { key: 'shift', header: this.translate.instant('rostering.requirements.shift'), cell: (row) => row.shiftName },
      { key: 'job', header: this.translate.instant('rostering.requirements.job'), cell: (row) => row.jobName },
      { key: 'day', header: this.translate.instant('rostering.requirements.columns.day'), cell: (row) => this.dayLabel(row.dayOfWeek) },
      {
        key: 'minCount',
        header: this.translate.instant('rostering.requirements.columns.minCount'),
        cell: (row) =>
          row.minimumJobGradeLevel
            ? `${row.minimumCount} ${this.translate.instant('rostering.requirements.gradeSuffix', { grade: row.minimumJobGradeLevel })}`
            : String(row.minimumCount),
      },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly requirementFilterSummary = computed(() =>
    this.showInactive() ? [this.translate.instant('common.showInactive')] : [],
  );

  protected readonly requirementRowActions = computed<DataTableRowAction<RosterRequirement>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-eye-slash', label: this.translate.instant('common.deactivate'), visible: (row) => row.isActive, onClick: (row) => this.toggleActive(row) },
      { icon: 'pi pi-eye', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleActive(row) },
    ];
  });
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  private static readonly REQUIREMENT_FIELDS: readonly FieldDefinition[] = [
    { key: 'orgUnitId', fieldType: 'select', required: true },
    { key: 'shiftId', fieldType: 'select', required: true },
    { key: 'jobId', fieldType: 'select', required: true },
    { key: 'dayOfWeek', fieldType: 'select' },
    { key: 'minimumCount', fieldType: 'number', required: true },
    { key: 'minimumJobGradeLevel', fieldType: 'number' },
  ];

  protected readonly form = buildFormGroup({ id: 'roster-requirement', fields: RosterRequirementsPage.REQUIREMENT_FIELDS }, { minimumCount: 1 });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'roster-requirement',
      fields: [
        { ...RosterRequirementsPage.REQUIREMENT_FIELDS[0], label: this.translate.instant('rostering.requirements.orgUnit'), props: { options: this.orgUnitFieldOptions(), placeholder: this.translate.instant('rostering.requirements.selectOrgUnitPlaceholder') } },
        { ...RosterRequirementsPage.REQUIREMENT_FIELDS[1], label: this.translate.instant('rostering.requirements.shift'), props: { options: this.shiftFieldOptions(), filter: true, placeholder: this.translate.instant('rostering.requirements.selectShiftPlaceholder') } },
        { ...RosterRequirementsPage.REQUIREMENT_FIELDS[2], label: this.translate.instant('rostering.requirements.job'), props: { options: this.jobFieldOptions(), filter: true, placeholder: this.translate.instant('rostering.requirements.selectJobPlaceholder') } },
        { ...RosterRequirementsPage.REQUIREMENT_FIELDS[3], label: this.translate.instant('rostering.requirements.dayOfWeek'), props: { options: this.weekdayFieldOptions(), showClear: true, placeholder: this.translate.instant('rostering.requirements.everyDay') } },
        { ...RosterRequirementsPage.REQUIREMENT_FIELDS[4], label: this.translate.instant('rostering.requirements.minimumCount') },
        { ...RosterRequirementsPage.REQUIREMENT_FIELDS[5], label: this.translate.instant('rostering.requirements.minimumJobGradeLevel'), props: { placeholder: this.translate.instant('rostering.requirements.optionalPlaceholder') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.shiftService.listShifts(null, false).subscribe((shifts) => this.shifts.set([...shifts]));
    this.jobService.list(null, null, false, 1, 200).subscribe((page) => this.jobs.set([...page.items]));
    this.loadRequirements();
    this.loadPolicies();
    this.loadCalendars();
  }

  protected dayLabel(dayName: string | null): string {
    if (!dayName) {
      return this.translate.instant('rostering.requirements.everyDay');
    }

    const index = DAY_TRANSLATION_KEYS.findIndex((key) => key.toLowerCase() === dayName.toLowerCase());
    return index >= 0 ? this.translate.instant(`rostering.days.${DAY_TRANSLATION_KEYS[index]}`) : dayName;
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

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.loadRequirements();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.orgUnitId || !value.shiftId || !value.jobId) {
      return;
    }

    this.creating.set(true);

    this.requirementService
      .create(
        {
          orgUnitId: value.orgUnitId,
          shiftId: value.shiftId,
          jobId: value.jobId,
          dayOfWeek: value.dayOfWeek === null ? null : Number(value.dayOfWeek),
          minimumCount: value.minimumCount,
          minimumJobGradeLevel: value.minimumJobGradeLevel,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('rostering.requirements.toast.created'));
          this.creating.set(false);
          this.form.reset({ minimumCount: 1 });
          this.loadRequirements();
        },
        error: () => {
          this.toastService.error(this.translate.instant('rostering.requirements.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected toggleActive(requirement: RosterRequirement): void {
    const nextActive = !requirement.isActive;

    this.requirementService.setActive(requirement.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'rostering.requirements.toast.activated' : 'rostering.requirements.toast.deactivated'));
        this.loadRequirements();
      },
      error: () => this.toastService.error(this.translate.instant('rostering.requirements.toast.updateStatusFailed')),
    });
  }

  protected loadRequirements(): void {
    this.requirementService.list(null, this.showInactive()).subscribe((requirements) => this.requirements.set([...requirements]));
  }

  // --- Scheduling Policies (P2 gap-analysis finding: rest/consecutive-days rules were hardcoded
  // constants) --- Editing a policy means revising it (a new, later-effective row), never mutating the
  // one being "edited", the same convention already established for end-of-service policies.

  protected editPolicy(policy: SchedulingPolicy): void {
    this.editingPolicyId.set(policy.id);
    this.policyForm.patchValue({
      facilityId: policy.facilityId,
      minimumRestHours: policy.minimumRestHours,
      maxConsecutiveDays: policy.maxConsecutiveDays,
      effectiveFrom: '',
    });
    this.policyForm.controls['facilityId'].disable();
  }

  protected cancelEditPolicy(): void {
    this.editingPolicyId.set(null);
    this.policyForm.controls['facilityId'].enable();
    this.policyForm.reset({ facilityId: null, minimumRestHours: 11, maxConsecutiveDays: 6, effectiveFrom: '' });
  }

  protected toggleShowInactivePolicies(): void {
    this.showInactivePolicies.update((value) => !value);
    this.loadPolicies();
  }

  protected togglePolicyActive(policy: SchedulingPolicy): void {
    const nextActive = !policy.isActive;

    this.schedulingPolicyService.setActive(policy.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'rostering.policies.toast.activated' : 'rostering.policies.toast.deactivated'));
        this.loadPolicies();
      },
      error: () => this.toastService.error(this.translate.instant('rostering.policies.toast.updateStatusFailed')),
    });
  }

  protected savePolicy(): void {
    if (this.policyForm.invalid) {
      return;
    }

    const value = this.policyForm.getRawValue();
    const editingId = this.editingPolicyId();
    this.savingPolicy.set(true);

    const request$: Observable<unknown> = editingId
      ? this.schedulingPolicyService.revise(
          { previousPolicyId: editingId, effectiveFrom: value.effectiveFrom, minimumRestHours: value.minimumRestHours, maxConsecutiveDays: value.maxConsecutiveDays },
          crypto.randomUUID(),
        )
      : this.schedulingPolicyService.create(
          { facilityId: value.facilityId, effectiveFrom: value.effectiveFrom, minimumRestHours: value.minimumRestHours, maxConsecutiveDays: value.maxConsecutiveDays },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(editingId ? 'rostering.policies.toast.revised' : 'rostering.policies.toast.created'));
        this.savingPolicy.set(false);
        this.cancelEditPolicy();
        this.loadPolicies();
      },
      error: () => {
        this.toastService.error(this.translate.instant('rostering.policies.toast.saveFailed'));
        this.savingPolicy.set(false);
      },
    });
  }

  private loadPolicies(): void {
    this.schedulingPolicyService.list(null, this.showInactivePolicies()).subscribe((policies) => this.policies.set([...policies]));
  }

  // --- Work Calendar (P2 gap-analysis finding, spec §46.1: weekend definitions lived per-shift, so two
  // shifts at the same facility could disagree on the weekend) --- Editing a calendar means revising it (a
  // new, later-effective row), never mutating the one being "edited", the same convention as Scheduling
  // Policies above.

  protected editCalendar(calendar: WorkCalendar): void {
    this.editingCalendarId.set(calendar.id);
    this.calendarForm.patchValue({
      facilityId: calendar.facilityId,
      weekendDay1: String(WEEKDAYS.find((d) => d.label === calendar.weekendDay1)?.value ?? 5),
      weekendDay2: calendar.weekendDay2 ? String(WEEKDAYS.find((d) => d.label === calendar.weekendDay2)?.value ?? null) : null,
      effectiveFrom: '',
    });
    this.calendarForm.controls['facilityId'].disable();
  }

  protected cancelEditCalendar(): void {
    this.editingCalendarId.set(null);
    this.calendarForm.controls['facilityId'].enable();
    this.calendarForm.reset({ facilityId: null, weekendDay1: '5', weekendDay2: '6', effectiveFrom: '' });
  }

  protected toggleShowInactiveCalendars(): void {
    this.showInactiveCalendars.update((value) => !value);
    this.loadCalendars();
  }

  protected toggleCalendarActive(calendar: WorkCalendar): void {
    const nextActive = !calendar.isActive;

    this.workCalendarService.setActive(calendar.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'rostering.workCalendar.toast.activated' : 'rostering.workCalendar.toast.deactivated'));
        this.loadCalendars();
      },
      error: () => this.toastService.error(this.translate.instant('rostering.workCalendar.toast.updateStatusFailed')),
    });
  }

  protected saveCalendar(): void {
    if (this.calendarForm.invalid) {
      return;
    }

    const value = this.calendarForm.getRawValue();
    const editingId = this.editingCalendarId();
    const weekendDay1 = Number(value.weekendDay1);
    const weekendDay2 = value.weekendDay2 === null ? null : Number(value.weekendDay2);
    this.savingCalendar.set(true);

    const request$: Observable<unknown> = editingId
      ? this.workCalendarService.revise(
          { previousCalendarId: editingId, effectiveFrom: value.effectiveFrom, weekendDay1, weekendDay2 },
          crypto.randomUUID(),
        )
      : this.workCalendarService.create(
          { facilityId: value.facilityId, effectiveFrom: value.effectiveFrom, weekendDay1, weekendDay2 },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(editingId ? 'rostering.workCalendar.toast.revised' : 'rostering.workCalendar.toast.created'));
        this.savingCalendar.set(false);
        this.cancelEditCalendar();
        this.loadCalendars();
      },
      error: () => {
        this.toastService.error(this.translate.instant('rostering.workCalendar.toast.saveFailed'));
        this.savingCalendar.set(false);
      },
    });
  }

  private loadCalendars(): void {
    this.workCalendarService.list(null, this.showInactiveCalendars()).subscribe((calendars) => this.calendars.set([...calendars]));
  }
}
