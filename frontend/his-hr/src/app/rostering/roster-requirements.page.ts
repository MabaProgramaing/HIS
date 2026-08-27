import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Roster Requirements</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Requirement</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field" for="requirement-facility">
                Facility
                <p-select
                  inputId="requirement-facility"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [ngModel]="selectedFacilityId()"
                  (ngModelChange)="onFacilityChange($event)"
                  [ngModelOptions]="{ standalone: true }"
                  placeholder="Select facility..."
                  [showClear]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="requirement-org-unit">
                Org Unit <span aria-hidden="true">*</span>
                <p-select
                  inputId="requirement-org-unit"
                  formControlName="orgUnitId"
                  [options]="orgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select org unit..."
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="requirement-shift">
                Shift <span aria-hidden="true">*</span>
                <p-select
                  inputId="requirement-shift"
                  formControlName="shiftId"
                  [options]="shiftOptions()"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Select shift..."
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="requirement-job">
                Job <span aria-hidden="true">*</span>
                <p-select
                  inputId="requirement-job"
                  formControlName="jobId"
                  [options]="jobs()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select job..."
                  [filter]="true"
                  fluid
                />
              </label>
              <label class="master-data-page__field" for="requirement-day">
                Day of Week
                <p-select
                  inputId="requirement-day"
                  formControlName="dayOfWeek"
                  [options]="weekdays"
                  optionLabel="label"
                  optionValue="value"
                  placeholder="Every day"
                  [showClear]="true"
                  fluid
                />
              </label>
              <gl-input label="Minimum Count" type="number" formControlName="minimumCount" [required]="true" />
              <gl-input label="Minimum Job Grade Level" type="number" formControlName="minimumJobGradeLevel" placeholder="optional" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Add Requirement</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">Requirements</h2>
              <label class="master-data-page__toggle" for="requirements-show-inactive">
                <p-checkbox
                  inputId="requirements-show-inactive"
                  [binary]="true"
                  [ngModel]="showInactive()"
                  (onChange)="toggleShowInactive()"
                />
                Show inactive
              </label>
            </div>

            <p-table [value]="requirements()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>Org Unit</th>
                  <th>Shift</th>
                  <th>Job</th>
                  <th>Day</th>
                  <th>Min. Count</th>
                  <th>Status</th>
                  <th class="master-data-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-r>
                <tr>
                  <td>{{ r.orgUnitName }}</td>
                  <td>{{ r.shiftName }}</td>
                  <td>{{ r.jobName }}</td>
                  <td>{{ r.dayOfWeek ?? 'Every day' }}</td>
                  <td>{{ r.minimumCount }}@if (r.minimumJobGradeLevel) { (grade ≥{{ r.minimumJobGradeLevel }}) }</td>
                  <td><p-tag [severity]="r.isActive ? 'success' : 'secondary'" [value]="r.isActive ? 'Active' : 'Inactive'" /></td>
                  <td class="master-data-page__actions-col">
                    <gl-button variant="ghost" (pressed)="toggleActive(r)">
                      {{ r.isActive ? 'Deactivate' : 'Activate' }}
                    </gl-button>
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="7" class="master-data-page__empty">No roster requirements defined yet.</td></tr>
              </ng-template>
            </p-table>
          </section>
        </div>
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
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly weekdays = [...WEEKDAYS];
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
          this.toastService.success('Roster requirement added.');
          this.creating.set(false);
          this.form.reset({ minimumCount: 1 });
          this.loadRequirements();
        },
        error: () => {
          this.toastService.error('Failed to add roster requirement.');
          this.creating.set(false);
        },
      });
  }

  protected toggleActive(requirement: RosterRequirement): void {
    const nextActive = !requirement.isActive;

    this.requirementService.setActive(requirement.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Requirement activated.' : 'Requirement deactivated.');
        this.loadRequirements();
      },
      error: () => this.toastService.error('Failed to update requirement status.'),
    });
  }

  private loadRequirements(): void {
    this.requirementService.list(null, this.showInactive()).subscribe((requirements) => this.requirements.set([...requirements]));
  }
}
