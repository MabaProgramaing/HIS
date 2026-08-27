import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { CheckboxModule } from 'primeng/checkbox';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { Job } from '../jobs/job.models';
import { JobService } from '../jobs/job.service';
import { JobGrade } from '../job-master-data/job-master-data.models';
import { JobMasterDataService } from '../job-master-data/job-master-data.service';
import { POSITION_EMPLOYMENT_TYPES, Position } from './position.models';
import { PositionService } from './position.service';

@Component({
  selector: 'his-hr-position-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, CheckboxModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="position-form">
        <h1>{{ isEditMode() ? 'Edit Position' : 'New Position' }}</h1>

        @if (isEditMode() && status()) {
          <div class="position-form__status-bar">
            <span>Status: <strong>{{ status() }}</strong></span>
            <div class="position-form__status-actions">
              @if (status() === 'Vacant') {
                <gl-button variant="secondary" [loading]="statusActionLoading()" (pressed)="freeze()">Freeze</gl-button>
                <gl-button variant="danger" [loading]="statusActionLoading()" (pressed)="abolish()">Abolish</gl-button>
              }
              @if (status() === 'Frozen') {
                <gl-button variant="secondary" [loading]="statusActionLoading()" (pressed)="unfreeze()">Unfreeze</gl-button>
                <gl-button variant="danger" [loading]="statusActionLoading()" (pressed)="abolish()">Abolish</gl-button>
              }
            </div>
          </div>
        }

        <form [formGroup]="form" (ngSubmit)="save()" class="position-form__card">
          <div class="position-form__section-title">Identification</div>

          <div class="position-form__row">
            @if (!isEditMode()) {
              <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. ICU-RN-017" />
              <label class="position-form__field" for="position-facilityId-1">
                Facility <span class="position-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="position-facilityId-1"
                formControlName="facilityId"
                [options]="facilities()"
                optionLabel="name"
                optionValue="id"
                placeholder="Select facility..."
                fluid
              />
            </label>
            } @else {
              <label class="position-form__field" for="position-jobId-2">
                Job <span class="position-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="position-jobId-2"
                formControlName="jobId"
                [options]="jobs()"
                optionLabel="name"
                optionValue="id"
                placeholder="Select job..."
                fluid
              />
            </label>
              <label class="position-form__field" for="position-orgUnitId-3">
                Org Unit <span class="position-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="position-orgUnitId-3"
                formControlName="orgUnitId"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                placeholder="Select org unit..."
                fluid
              />
            </label>
            }
          </div>

          @if (!isEditMode()) {
            <div class="position-form__row">
              <label class="position-form__field" for="position-orgUnitId-4">
                Org Unit <span class="position-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="position-orgUnitId-4"
                formControlName="orgUnitId"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                placeholder="Select org unit..."
                fluid
              />
            </label>
              <label class="position-form__field" for="position-jobId-5">
                Job <span class="position-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="position-jobId-5"
                formControlName="jobId"
                [options]="jobs()"
                optionLabel="name"
                optionValue="id"
                placeholder="Select job..."
                fluid
              />
            </label>
            </div>
          }

          <div class="position-form__section-title">Classification</div>

          <div class="position-form__row">
            <label class="position-form__field" for="position-employmentType-6">
              Employment Type <span class="position-form__required" aria-hidden="true">*</span>
              <p-select
                inputId="position-employmentType-6"
                formControlName="employmentType"
                [options]="employmentTypes"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>
            <gl-input label="FTE" formControlName="fte" type="number" [required]="true" placeholder="1.0" />
          </div>

          <div class="position-form__row">
            <label class="position-form__field" for="position-costCenterId-7">
              Cost Center
              <p-select
                inputId="position-costCenterId-7"
                formControlName="costCenterId"
                [options]="costCenters()"
                optionLabel="name"
                optionValue="id"
                placeholder="— (none)"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="position-form__field" for="position-jobGradeId-8">
              Job Grade
              <p-select
                inputId="position-jobGradeId-8"
                formControlName="jobGradeId"
                [options]="jobGrades()"
                optionLabel="name"
                optionValue="id"
                placeholder="— (none)"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <div class="position-form__row">
            <gl-input label="Budgeted Salary" formControlName="budgetedSalary" type="number" />
          </div>

          <div class="position-form__section-title">Reporting</div>

          <div class="position-form__row">
            <label class="position-form__field" for="position-reportingPositionId-9">
              Reporting Position
              <p-select
                inputId="position-reportingPositionId-9"
                formControlName="reportingPositionId"
                [options]="allPositions()"
                optionLabel="code"
                optionValue="id"
                placeholder="— (none)"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="position-form__field" for="position-functionalManagerPositionId-10">
              Functional Manager Position
              <p-select
                inputId="position-functionalManagerPositionId-10"
                formControlName="functionalManagerPositionId"
                [options]="allPositions()"
                optionLabel="code"
                optionValue="id"
                placeholder="— (none)"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <div class="position-form__checkbox-row">
            <label class="position-form__checkbox" for="position-isTemporary">
              <p-checkbox inputId="position-isTemporary" [binary]="true" formControlName="isTemporary" />
              Temporary
            </label>
            <label class="position-form__checkbox" for="position-isActingRole">
              <p-checkbox inputId="position-isActingRole" [binary]="true" formControlName="isActingRole" />
              Acting role
            </label>
            <label class="position-form__checkbox" for="position-isBudgeted">
              <p-checkbox inputId="position-isBudgeted" [binary]="true" formControlName="isBudgeted" />
              Budgeted
            </label>
          </div>

          <div class="position-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
            @if (isEditMode()) {
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ isActive() ? 'Deactivate' : 'Activate' }}
              </gl-button>
            }
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './position-form.page.scss',
})
export class PositionFormPage {
  private readonly positionService = inject(PositionService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly jobService = inject(JobService);
  private readonly jobMasterDataService = inject(JobMasterDataService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly employmentTypes = [...POSITION_EMPLOYMENT_TYPES];
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly jobs = signal<Job[]>([]);
  protected readonly jobGrades = signal<JobGrade[]>([]);
  protected readonly allPositions = signal<Position[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);
  protected readonly status = signal<string | null>(null);
  protected readonly statusActionLoading = signal(false);

  private positionId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    facilityId: [null as string | null, Validators.required],
    orgUnitId: [null as string | null, Validators.required],
    jobId: [null as string | null, Validators.required],
    employmentType: [1, Validators.required],
    fte: [1.0, [Validators.required, Validators.min(0.01), Validators.max(1)]],
    costCenterId: [null as string | null],
    jobGradeId: [null as string | null],
    budgetedSalary: [null as number | null],
    reportingPositionId: [null as string | null],
    functionalManagerPositionId: [null as string | null],
    isTemporary: [false],
    isActingRole: [false],
    isBudgeted: [true],
  });

  constructor() {
    this.jobService.list(null, null, false, 1, 200).subscribe((page) => this.jobs.set([...page.items]));
    this.jobMasterDataService.listJobGrades().subscribe((grades) => this.jobGrades.set(grades));
    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.positionId = id;
      this.isEditMode.set(true);
      this.form.controls.code.disable();
      this.form.controls.facilityId.disable();

      this.positionService.getById(id).subscribe((position) => {
        this.status.set(position.status);
        this.loadFacilityScopedLists(position.facilityId, position.id);

        this.form.patchValue({
          code: position.code,
          facilityId: position.facilityId,
          orgUnitId: position.orgUnitId,
          jobId: position.jobId,
          employmentType: this.employmentTypes.find((t) => t.name === position.employmentType)?.value ?? 1,
          fte: position.fte,
          costCenterId: position.costCenterId,
          jobGradeId: position.jobGradeId,
          budgetedSalary: position.budgetedSalary,
          reportingPositionId: position.reportingPositionId,
          functionalManagerPositionId: position.functionalManagerPositionId,
          isTemporary: position.isTemporary,
          isActingRole: position.isActingRole,
          isBudgeted: position.isBudgeted,
        });
        this.isActive.set(position.isActive);
      });
    } else {
      this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    }
  }

  private onFacilityChange(facilityId: string | null): void {
    this.form.controls.orgUnitId.setValue(null);
    this.orgUnits.set([]);
    this.costCenters.set([]);
    this.allPositions.set([]);

    if (facilityId) {
      this.loadFacilityScopedLists(facilityId, this.positionId);
    }
  }

  private loadFacilityScopedLists(facilityId: string, excludePositionId: string | null): void {
    this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    this.costCenterService.list(facilityId, null, false, 1, 200).subscribe((page) => this.costCenters.set([...page.items]));
    this.positionService.list(facilityId, null, null, null, false, 1, 200).subscribe((page) => {
      this.allPositions.set(page.items.filter((p) => p.id !== excludePositionId));
    });
  }

  protected cancel(): void {
    this.router.navigate(['/positions']);
  }

  protected toggleActive(): void {
    if (!this.positionId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.positionService.setActive(this.positionId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(nextActive ? 'Position activated.' : 'Position deactivated.');
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error('Failed to update position status.');
        this.togglingActive.set(false);
      },
    });
  }

  protected freeze(): void {
    this.runStatusAction(this.positionService.freeze(this.positionId as string), 'Position frozen.');
  }

  protected unfreeze(): void {
    this.runStatusAction(this.positionService.unfreeze(this.positionId as string), 'Position unfrozen.');
  }

  protected abolish(): void {
    this.runStatusAction(this.positionService.abolish(this.positionId as string), 'Position abolished.');
  }

  private runStatusAction(request$: import('rxjs').Observable<void>, successMessage: string): void {
    if (!this.positionId) {
      return;
    }

    this.statusActionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.positionService.getById(this.positionId as string).subscribe((position) => this.status.set(position.status));
        this.statusActionLoading.set(false);
      },
      error: () => {
        this.toastService.error('That action is not valid for this position right now.');
        this.statusActionLoading.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.orgUnitId === null || value.jobId === null) {
      return;
    }

    this.saving.set(true);

    if (this.isEditMode()) {
      this.positionService
        .update({
          id: this.positionId as string,
          jobId: value.jobId,
          orgUnitId: value.orgUnitId,
          employmentType: value.employmentType,
          costCenterId: value.costCenterId,
          jobGradeId: value.jobGradeId,
          fte: value.fte,
          budgetedSalary: value.budgetedSalary,
          reportingPositionId: value.reportingPositionId,
          functionalManagerPositionId: value.functionalManagerPositionId,
          isTemporary: value.isTemporary,
          isActingRole: value.isActingRole,
          isBudgeted: value.isBudgeted,
        })
        .subscribe({
          next: () => {
            this.toastService.success('Position updated.');
            this.router.navigate(['/positions']);
          },
          error: () => {
            this.toastService.error('Failed to save position.');
            this.saving.set(false);
          },
        });
      return;
    }

    if (value.facilityId === null) {
      return;
    }

    this.positionService
      .create(
        {
          code: value.code,
          jobId: value.jobId,
          facilityId: value.facilityId,
          orgUnitId: value.orgUnitId,
          employmentType: value.employmentType,
          costCenterId: value.costCenterId,
          jobGradeId: value.jobGradeId,
          fte: value.fte,
          budgetedSalary: value.budgetedSalary,
          reportingPositionId: value.reportingPositionId,
          functionalManagerPositionId: value.functionalManagerPositionId,
          isTemporary: value.isTemporary,
          isActingRole: value.isActingRole,
          isBudgeted: value.isBudgeted,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Position created.');
          this.router.navigate(['/positions']);
        },
        error: () => {
          this.toastService.error('Failed to save position.');
          this.saving.set(false);
        },
      });
  }
}
