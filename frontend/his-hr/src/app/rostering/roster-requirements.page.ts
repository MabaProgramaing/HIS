import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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

/** `WEEKDAYS[].value` matches System.DayOfWeek (Sunday = 0); index maps positionally to `rostering.days.*`. */
const DAY_TRANSLATION_KEYS = ['sunday', 'monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday'];

type RosterRequirementsTab = 'requirements' | 'policies';

@Component({
  selector: 'his-hr-roster-requirements-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TableModule,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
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
            {{ 'rostering.requirements.tabs.policies' | translate }}
          </button>
        </div>

        @if (activeTab() === 'requirements') {
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'rostering.requirements.newTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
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
              <label class="master-data-page__field" for="requirement-org-unit">
                {{ 'rostering.requirements.orgUnit' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="requirement-org-unit"
                  formControlName="orgUnitId"
                  [options]="orgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'rostering.requirements.selectOrgUnitPlaceholder' | translate"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="requirement-shift">
                {{ 'rostering.requirements.shift' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="requirement-shift"
                  formControlName="shiftId"
                  [options]="shiftOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'rostering.requirements.selectShiftPlaceholder' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="requirement-job">
                {{ 'rostering.requirements.job' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="requirement-job"
                  formControlName="jobId"
                  [options]="jobs()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'rostering.requirements.selectJobPlaceholder' | translate"
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="requirement-day">
                {{ 'rostering.requirements.dayOfWeek' | translate }}
                <p-select
                  inputId="requirement-day"
                  formControlName="dayOfWeek"
                  [options]="weekdays()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'rostering.requirements.everyDay' | translate"
                  [showClear]="true"
                  fluid
                />
              </label>
              <gl-input [label]="'rostering.requirements.minimumCount' | translate" type="number" formControlName="minimumCount" [required]="true" />
              <gl-input
                [label]="'rostering.requirements.minimumJobGradeLevel' | translate"
                type="number"
                formControlName="minimumJobGradeLevel"
                [placeholder]="'rostering.requirements.optionalPlaceholder' | translate"
              />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'rostering.requirements.addButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'rostering.requirements.listTitle' | translate }}</h2>
              <label class="master-data-page__toggle" for="requirements-show-inactive">
                <p-checkbox
                  inputId="requirements-show-inactive"
                  [binary]="true"
                  [ngModel]="showInactive()"
                  (onChange)="toggleShowInactive()"
                />
                {{ 'common.showInactive' | translate }}
              </label>
            </div>

            <p-table [value]="requirements()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'rostering.requirements.orgUnit' | translate }}</th>
                  <th>{{ 'rostering.requirements.shift' | translate }}</th>
                  <th>{{ 'rostering.requirements.job' | translate }}</th>
                  <th>{{ 'rostering.requirements.columns.day' | translate }}</th>
                  <th>{{ 'rostering.requirements.columns.minCount' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-r>
                <tr>
                  <td>{{ r.orgUnitName }}</td>
                  <td>{{ r.shiftName }}</td>
                  <td>{{ r.jobName }}</td>
                  <td>{{ dayLabel(r.dayOfWeek) }}</td>
                  <td>{{ r.minimumCount }}@if (r.minimumJobGradeLevel) { {{ translate.instant('rostering.requirements.gradeSuffix', { grade: r.minimumJobGradeLevel }) }} }</td>
                  <td><p-tag [severity]="r.isActive ? 'success' : 'secondary'" [value]="(r.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                  <td class="master-data-page__actions-col">
                    <gl-button variant="ghost" (pressed)="toggleActive(r)">
                      {{ (r.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                    </gl-button>
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="7" class="master-data-page__empty">{{ 'rostering.requirements.empty' | translate }}</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
        }

        @if (activeTab() === 'policies') {
        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">
              {{ (editingPolicyId() ? 'rostering.policies.editTitle' : 'rostering.policies.newTitle') | translate }}
            </h2>

            <form [formGroup]="policyForm" (ngSubmit)="savePolicy()" class="master-data-page__form">
              <label class="master-data-page__field">
                {{ 'common.facility' | translate }}
                <select class="master-data-page__select" formControlName="facilityId" [disabled]="!!editingPolicyId()">
                  <option [ngValue]="null">{{ 'rostering.policies.allFacilitiesGlobal' | translate }}</option>
                  @for (facility of facilities(); track facility.id) {
                    <option [ngValue]="facility.id">{{ facility.name }}</option>
                  }
                </select>
              </label>

              <gl-input [label]="'rostering.policies.minimumRestHours' | translate" type="number" formControlName="minimumRestHours" [required]="true" placeholder="e.g. 11" />
              <gl-input [label]="'rostering.policies.maxConsecutiveDays' | translate" type="number" formControlName="maxConsecutiveDays" [required]="true" placeholder="e.g. 6" />
              <gl-input
                [label]="'rostering.policies.effectiveFrom' | translate"
                type="date"
                placeholder="YYYY-MM-DD"
                formControlName="effectiveFrom"
                [required]="true"
              />

              <div class="master-data-page__form-actions">
                @if (editingPolicyId()) {
                  <gl-button type="button" variant="secondary" (pressed)="cancelEditPolicy()">{{ 'common.cancel' | translate }}</gl-button>
                }
                <gl-button [loading]="savingPolicy()" [disabled]="policyForm.invalid" (pressed)="savePolicy()">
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
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class RosterRequirementsPage {
  private readonly requirementService = inject(RosterRequirementService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly shiftService = inject(ShiftService);
  private readonly jobService = inject(JobService);
  private readonly schedulingPolicyService = inject(SchedulingPolicyService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<RosterRequirementsTab>('requirements');

  protected readonly policies = signal<SchedulingPolicy[]>([]);
  protected readonly showInactivePolicies = signal(false);
  protected readonly savingPolicy = signal(false);
  protected readonly editingPolicyId = signal<string | null>(null);

  protected readonly policyForm = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null],
    minimumRestHours: [11, [Validators.required, Validators.min(0.01)]],
    maxConsecutiveDays: [6, [Validators.required, Validators.min(1)]],
    effectiveFrom: ['', Validators.required],
  });

  protected readonly weekdays = computed(() => {
    this.translate.currentLang();
    return WEEKDAYS.map((d) => ({ value: d.value, label: this.translate.instant(`rostering.days.${DAY_TRANSLATION_KEYS[d.value]}`) }));
  });
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly selectedFacilityId = signal<string | null>(null);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly shifts = signal<Shift[]>([]);
  protected readonly shiftOptions = computed(() => this.shifts().map((s) => ({ label: `${s.code} — ${s.name}`, value: s.id })));
  protected readonly jobs = signal<Job[]>([]);
  protected readonly requirements = signal<RosterRequirement[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    orgUnitId: [null as string | null, Validators.required],
    shiftId: [null as string | null, Validators.required],
    jobId: [null as string | null, Validators.required],
    dayOfWeek: [null as number | null],
    minimumCount: [1, Validators.required],
    minimumJobGradeLevel: [null as number | null],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.shiftService.listShifts(null, false).subscribe((shifts) => this.shifts.set([...shifts]));
    this.jobService.list(null, null, false, 1, 200).subscribe((page) => this.jobs.set([...page.items]));
    this.loadRequirements();
    this.loadPolicies();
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
    this.form.controls.orgUnitId.setValue(null);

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
          dayOfWeek: value.dayOfWeek,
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

  private loadRequirements(): void {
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
    this.policyForm.controls.facilityId.disable();
  }

  protected cancelEditPolicy(): void {
    this.editingPolicyId.set(null);
    this.policyForm.controls.facilityId.enable();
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
}
