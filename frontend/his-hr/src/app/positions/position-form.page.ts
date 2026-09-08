import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
import { POSITION_EMPLOYMENT_TYPES, POSITION_STATUSES, Position } from './position.models';
import { PositionService } from './position.service';

@Component({
  selector: 'his-hr-position-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    SelectModule,
    CheckboxModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="position-form">
        <h1>{{ (isEditMode() ? 'positions.form.editTitle' : 'positions.form.newTitle') | translate }}</h1>

        @if (isEditMode() && status()) {
          <div class="position-form__status-bar">
            <span>{{ 'common.status' | translate }}: <span class="position-form__badge" [class]="'position-form__badge--' + badgeTone(status())">{{ statusLabel() }}</span></span>
            <div class="position-form__status-actions">
              @if (status() === 'Vacant') {
                <gl-button variant="secondary" [loading]="statusActionLoading()" (pressed)="freeze()">{{ 'positions.form.freeze' | translate }}</gl-button>
                <gl-button variant="danger" [loading]="statusActionLoading()" (pressed)="abolish()">{{ 'positions.form.abolish' | translate }}</gl-button>
              }
              @if (status() === 'Frozen') {
                <gl-button variant="secondary" [loading]="statusActionLoading()" (pressed)="unfreeze()">{{ 'positions.form.unfreeze' | translate }}</gl-button>
                <gl-button variant="danger" [loading]="statusActionLoading()" (pressed)="abolish()">{{ 'positions.form.abolish' | translate }}</gl-button>
              }
            </div>
          </div>
        }

        <form [formGroup]="form" (ngSubmit)="save()" class="position-form__card">
          <div class="position-form__section-title">{{ 'positions.form.sectionIdentification' | translate }}</div>

          <div class="position-form__row">
            @if (!isEditMode()) {
              <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. ICU-RN-017" />
              <label class="position-form__field" for="position-facilityId-1">
                {{ 'common.facility' | translate }} <span class="position-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="position-facilityId-1"
                formControlName="facilityId"
                [options]="facilities()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'positions.form.selectFacility' | translate"
                fluid
              />
            </label>
            } @else {
              <label class="position-form__field" for="position-jobId-2">
                {{ 'positions.form.job' | translate }} <span class="position-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="position-jobId-2"
                formControlName="jobId"
                [options]="jobs()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'positions.form.selectJob' | translate"
                fluid
              />
            </label>
              <label class="position-form__field" for="position-orgUnitId-3">
                {{ 'positions.form.orgUnit' | translate }} <span class="position-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="position-orgUnitId-3"
                formControlName="orgUnitId"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'positions.form.selectOrgUnit' | translate"
                fluid
              />
            </label>
            }
          </div>

          @if (!isEditMode()) {
            <div class="position-form__row">
              <label class="position-form__field" for="position-orgUnitId-4">
                {{ 'positions.form.orgUnit' | translate }} <span class="position-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="position-orgUnitId-4"
                formControlName="orgUnitId"
                [options]="orgUnits()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'positions.form.selectOrgUnit' | translate"
                fluid
              />
            </label>
              <label class="position-form__field" for="position-jobId-5">
                {{ 'positions.form.job' | translate }} <span class="position-form__required" aria-hidden="true">*</span>
                <p-select
                inputId="position-jobId-5"
                formControlName="jobId"
                [options]="jobs()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'positions.form.selectJob' | translate"
                fluid
              />
            </label>
            </div>
          }

          <div class="position-form__section-title">{{ 'positions.form.sectionClassification' | translate }}</div>

          <div class="position-form__row">
            <label class="position-form__field" for="position-employmentType-6">
              {{ 'positions.form.employmentType' | translate }} <span class="position-form__required" aria-hidden="true">*</span>
              <p-select
                inputId="position-employmentType-6"
                formControlName="employmentType"
                [options]="employmentTypeOptions()"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>
            <gl-input [label]="'positions.form.fte' | translate" formControlName="fte" type="number" [required]="true" placeholder="1.0" />
          </div>

          <div class="position-form__row">
            <label class="position-form__field" for="position-costCenterId-7">
              {{ 'positions.form.costCenter' | translate }}
              <p-select
                inputId="position-costCenterId-7"
                formControlName="costCenterId"
                [options]="costCenters()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'positions.form.noneOption' | translate"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="position-form__field" for="position-jobGradeId-8">
              {{ 'jobs.form.jobGrade' | translate }}
              <p-select
                inputId="position-jobGradeId-8"
                formControlName="jobGradeId"
                [options]="jobGrades()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'jobs.form.noneOption' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <div class="position-form__row">
            <gl-input [label]="'positions.form.budgetedSalary' | translate" formControlName="budgetedSalary" type="number" />
          </div>

          <div class="position-form__section-title">{{ 'positions.form.sectionReporting' | translate }}</div>

          <div class="position-form__row">
            <label class="position-form__field" for="position-reportingPositionId-9">
              {{ 'positions.form.reportingPosition' | translate }}
              <p-select
                inputId="position-reportingPositionId-9"
                formControlName="reportingPositionId"
                [options]="allPositions()"
                optionLabel="code"
                optionValue="id"
                [placeholder]="'positions.form.noneOption' | translate"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="position-form__field" for="position-functionalManagerPositionId-10">
              {{ 'positions.form.functionalManagerPosition' | translate }}
              <p-select
                inputId="position-functionalManagerPositionId-10"
                formControlName="functionalManagerPositionId"
                [options]="allPositions()"
                optionLabel="code"
                optionValue="id"
                [placeholder]="'positions.form.noneOption' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <div class="position-form__checkbox-row">
            <label class="position-form__checkbox" for="position-isTemporary">
              <p-checkbox inputId="position-isTemporary" [binary]="true" formControlName="isTemporary" />
              {{ 'positions.form.temporary' | translate }}
            </label>
            <label class="position-form__checkbox" for="position-isActingRole">
              <p-checkbox inputId="position-isActingRole" [binary]="true" formControlName="isActingRole" />
              {{ 'positions.form.actingRole' | translate }}
            </label>
            <label class="position-form__checkbox" for="position-isBudgeted">
              <p-checkbox inputId="position-isBudgeted" [binary]="true" formControlName="isBudgeted" />
              {{ 'positions.form.budgeted' | translate }}
            </label>
          </div>

          <div class="position-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            @if (isEditMode()) {
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            }
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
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
  private readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;

  protected readonly employmentTypeOptions = computed(() => {
    this.translate.currentLang();
    return POSITION_EMPLOYMENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`positions.employmentTypes.${t.translationKey}`) }));
  });
  protected readonly statusLabel = computed(() => {
    this.translate.currentLang();
    const current = this.status();
    const match = POSITION_STATUSES.find((s) => s.name === current);
    return match ? this.translate.instant(`positions.statuses.${match.translationKey}`) : current;
  });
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
          employmentType: POSITION_EMPLOYMENT_TYPES.find((t) => t.name === position.employmentType)?.value ?? 1,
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
        this.toastService.success(this.translate.instant(nextActive ? 'positions.toast.activated' : 'positions.toast.deactivated'));
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('positions.toast.updateStatusFailed'));
        this.togglingActive.set(false);
      },
    });
  }

  protected freeze(): void {
    this.runStatusAction(this.positionService.freeze(this.positionId as string), 'positions.toast.frozen');
  }

  protected unfreeze(): void {
    this.runStatusAction(this.positionService.unfreeze(this.positionId as string), 'positions.toast.unfrozen');
  }

  protected abolish(): void {
    this.runStatusAction(this.positionService.abolish(this.positionId as string), 'positions.toast.abolished');
  }

  private runStatusAction(request$: import('rxjs').Observable<void>, successMessageKey: string): void {
    if (!this.positionId) {
      return;
    }

    this.statusActionLoading.set(true);

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(successMessageKey));
        this.positionService.getById(this.positionId as string).subscribe((position) => this.status.set(position.status));
        this.statusActionLoading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('positions.toast.statusActionFailed'));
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
            this.toastService.success(this.translate.instant('positions.toast.updated'));
            this.router.navigate(['/positions']);
          },
          error: () => {
            this.toastService.error(this.translate.instant('positions.toast.saveFailed'));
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
          this.toastService.success(this.translate.instant('positions.toast.created'));
          this.router.navigate(['/positions']);
        },
        error: () => {
          this.toastService.error(this.translate.instant('positions.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }
}
