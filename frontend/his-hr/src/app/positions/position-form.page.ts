import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, HrNavComponent, TranslatePipe],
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

        <form (ngSubmit)="save()" class="position-form__card">
          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

          <div class="position-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            @if (isEditMode()) {
              <gl-button variant="danger" [loading]="togglingActive()" (pressed)="toggleActive()">
                {{ (isActive() ? 'common.deactivate' : 'common.activate') | translate }}
              </gl-button>
            }
            <gl-button [loading]="saving()" [disabled]="!formState.valid()" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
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

  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly orgUnitFieldOptions = computed<readonly FieldOption[]>(() => this.orgUnits().map((u) => ({ id: u.id, label: u.name })));
  protected readonly jobFieldOptions = computed<readonly FieldOption[]>(() => this.jobs().map((j) => ({ id: j.id, label: j.name })));
  protected readonly costCenterFieldOptions = computed<readonly FieldOption[]>(() => this.costCenters().map((c) => ({ id: c.id, label: c.name })));
  protected readonly jobGradeFieldOptions = computed<readonly FieldOption[]>(() => this.jobGrades().map((g) => ({ id: g.id, label: g.name })));
  protected readonly positionFieldOptions = computed<readonly FieldOption[]>(() => this.allPositions().map((p) => ({ id: p.id, label: p.code })));
  protected readonly employmentTypeFieldOptions = computed<readonly FieldOption[]>(() => this.employmentTypeOptions().map((t) => ({ id: String(t.value), label: t.label })));

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'facilityId', fieldType: 'select', required: true },
    { key: 'orgUnitId', fieldType: 'select', required: true },
    { key: 'jobId', fieldType: 'select', required: true },
    { key: 'employmentType', fieldType: 'select', required: true },
    { key: 'fte', fieldType: 'number', required: true, validators: [Validators.min(0.01), Validators.max(1)] },
    { key: 'costCenterId', fieldType: 'select' },
    { key: 'jobGradeId', fieldType: 'select' },
    { key: 'budgetedSalary', fieldType: 'number' },
    { key: 'reportingPositionId', fieldType: 'select' },
    { key: 'functionalManagerPositionId', fieldType: 'select' },
    { key: 'isTemporary', fieldType: 'checkbox' },
    { key: 'isActingRole', fieldType: 'checkbox' },
    { key: 'isBudgeted', fieldType: 'checkbox' },
  ];

  protected readonly form = buildFormGroup(
    { id: 'position', fields: PositionFormPage.FORM_FIELDS },
    { employmentType: '1', fte: 1.0, isTemporary: false, isActingRole: false, isBudgeted: true },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const editMode = this.isEditMode();

    const fieldsByKey: Record<string, FieldDefinition> = {
      code: { ...PositionFormPage.FORM_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'e.g. ICU-RN-017' } },
      facilityId: { ...PositionFormPage.FORM_FIELDS[1], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), placeholder: this.translate.instant('positions.form.selectFacility') } },
      orgUnitId: { ...PositionFormPage.FORM_FIELDS[2], label: this.translate.instant('positions.form.orgUnit'), props: { options: this.orgUnitFieldOptions(), placeholder: this.translate.instant('positions.form.selectOrgUnit') } },
      jobId: { ...PositionFormPage.FORM_FIELDS[3], label: this.translate.instant('positions.form.job'), props: { options: this.jobFieldOptions(), placeholder: this.translate.instant('positions.form.selectJob') } },
      employmentType: { ...PositionFormPage.FORM_FIELDS[4], label: this.translate.instant('positions.form.employmentType'), props: { options: this.employmentTypeFieldOptions() } },
      fte: { ...PositionFormPage.FORM_FIELDS[5], label: this.translate.instant('positions.form.fte'), props: { placeholder: '1.0' } },
      costCenterId: { ...PositionFormPage.FORM_FIELDS[6], label: this.translate.instant('positions.form.costCenter'), props: { options: this.costCenterFieldOptions(), showClear: true, placeholder: this.translate.instant('positions.form.noneOption') } },
      jobGradeId: { ...PositionFormPage.FORM_FIELDS[7], label: this.translate.instant('jobs.form.jobGrade'), props: { options: this.jobGradeFieldOptions(), showClear: true, placeholder: this.translate.instant('jobs.form.noneOption') } },
      budgetedSalary: { ...PositionFormPage.FORM_FIELDS[8], label: this.translate.instant('positions.form.budgetedSalary') },
      reportingPositionId: { ...PositionFormPage.FORM_FIELDS[9], label: this.translate.instant('positions.form.reportingPosition'), props: { options: this.positionFieldOptions(), showClear: true, placeholder: this.translate.instant('positions.form.noneOption') } },
      functionalManagerPositionId: { ...PositionFormPage.FORM_FIELDS[10], label: this.translate.instant('positions.form.functionalManagerPosition'), props: { options: this.positionFieldOptions(), showClear: true, placeholder: this.translate.instant('positions.form.noneOption') } },
      isTemporary: { ...PositionFormPage.FORM_FIELDS[11], label: this.translate.instant('positions.form.temporary') },
      isActingRole: { ...PositionFormPage.FORM_FIELDS[12], label: this.translate.instant('positions.form.actingRole') },
      isBudgeted: { ...PositionFormPage.FORM_FIELDS[13], label: this.translate.instant('positions.form.budgeted') },
    };

    const keys = editMode
      ? ['jobId', 'orgUnitId', 'employmentType', 'fte', 'costCenterId', 'jobGradeId', 'budgetedSalary', 'reportingPositionId', 'functionalManagerPositionId', 'isTemporary', 'isActingRole', 'isBudgeted']
      : ['code', 'facilityId', 'orgUnitId', 'jobId', 'employmentType', 'fte', 'costCenterId', 'jobGradeId', 'budgetedSalary', 'reportingPositionId', 'functionalManagerPositionId', 'isTemporary', 'isActingRole', 'isBudgeted'];

    return { id: 'position', fields: keys.map((key) => fieldsByKey[key]) };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.jobService.list(null, null, false, 1, 200).subscribe((page) => this.jobs.set([...page.items]));
    this.jobMasterDataService.listJobGrades().subscribe((grades) => this.jobGrades.set(grades));
    this.form.controls['facilityId'].valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.positionId = id;
      this.isEditMode.set(true);
      this.form.controls['code'].disable();
      this.form.controls['facilityId'].disable();

      this.positionService.getById(id).subscribe((position) => {
        this.status.set(position.status);
        this.loadFacilityScopedLists(position.facilityId, position.id);

        this.form.patchValue({
          code: position.code,
          facilityId: position.facilityId,
          orgUnitId: position.orgUnitId,
          jobId: position.jobId,
          employmentType: String(POSITION_EMPLOYMENT_TYPES.find((t) => t.name === position.employmentType)?.value ?? 1),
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
    this.form.controls['orgUnitId'].setValue(null);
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
          employmentType: Number(value.employmentType),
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
          employmentType: Number(value.employmentType),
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
