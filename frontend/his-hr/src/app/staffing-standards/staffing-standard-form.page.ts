import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { Job } from '../jobs/job.models';
import { JobService } from '../jobs/job.service';
import { WORKLOAD_METRIC_TYPES } from './staffing-standard.models';
import { StaffingStandardService } from './staffing-standard.service';

@Component({
  selector: 'his-hr-staffing-standard-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="we-form">
        <h1>{{ (isEditMode() ? 'staffingStandards.form.editTitle' : 'staffingStandards.form.newTitle') | translate }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="we-form__card">
          @if (!isEditMode()) {
            <div class="we-form__row">
              <label class="we-form__field">
                {{ 'common.facility' | translate }} <span class="we-form__required" aria-hidden="true">*</span>
                <select class="we-form__select" formControlName="facilityId">
                  <option [ngValue]="null">{{ 'staffingStandards.form.selectFacility' | translate }}</option>
                  @for (facility of facilities(); track facility.id) {
                    <option [ngValue]="facility.id">{{ facility.name }}</option>
                  }
                </select>
              </label>

              <label class="we-form__field">
                {{ 'staffingStandards.form.orgUnit' | translate }} <span class="we-form__required" aria-hidden="true">*</span>
                <select class="we-form__select" formControlName="orgUnitId">
                  <option [ngValue]="null">{{ 'staffingStandards.form.selectOrgUnit' | translate }}</option>
                  @for (unit of orgUnits(); track unit.id) {
                    <option [ngValue]="unit.id">{{ unit.name }}</option>
                  }
                </select>
              </label>
            </div>

            <div class="we-form__row">
              <label class="we-form__field">
                {{ 'staffingStandards.form.job' | translate }} <span class="we-form__required" aria-hidden="true">*</span>
                <select class="we-form__select" formControlName="jobId">
                  <option [ngValue]="null">{{ 'staffingStandards.form.selectJob' | translate }}</option>
                  @for (job of jobs(); track job.id) {
                    <option [ngValue]="job.id">{{ job.name }}</option>
                  }
                </select>
              </label>
            </div>
          }

          <div class="we-form__row">
            <label class="we-form__field">
              {{ 'staffingStandards.form.metricType' | translate }} <span class="we-form__required" aria-hidden="true">*</span>
              <select class="we-form__select" formControlName="metricType">
                @for (metric of metricTypes(); track metric.value) {
                  <option [ngValue]="metric.value">{{ metric.label }}</option>
                }
              </select>
            </label>

            <gl-input [label]="'staffingStandards.form.workloadUnitsPerStaff' | translate" formControlName="workloadUnitsPerStaff" type="number" [required]="true" />
          </div>

          <div class="we-form__row">
            <gl-input type="date" [label]="'staffingStandards.form.effectiveFrom' | translate" formControlName="effectiveFrom" [required]="true" placeholder="YYYY-MM-DD" />
            <gl-input type="date" [label]="'staffingStandards.form.effectiveTo' | translate" formControlName="effectiveTo" placeholder="YYYY-MM-DD (optional)" />
          </div>

          <div class="we-form__actions">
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
  styleUrl: '../workforce-establishments/workforce-establishment-form.page.scss',
})
export class StaffingStandardFormPage {
  private readonly standardService = inject(StaffingStandardService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly jobService = inject(JobService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly metricTypes = computed(() => {
    this.translate.currentLang();
    return WORKLOAD_METRIC_TYPES.map((m) => ({ value: m.value, label: this.translate.instant(`staffingStandards.metricTypes.${m.translationKey}`) }));
  });

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly jobs = signal<Job[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private standardId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    orgUnitId: [null as string | null, Validators.required],
    jobId: [null as string | null, Validators.required],
    metricType: [1, Validators.required],
    workloadUnitsPerStaff: [1, [Validators.required, Validators.min(0.01)]],
    effectiveFrom: ['', Validators.required],
    effectiveTo: [''],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.jobService.list(null, null, false, 1, 200).subscribe((page) => this.jobs.set([...page.items]));

    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.standardId = id;
      this.isEditMode.set(true);
      this.form.controls.facilityId.disable();
      this.form.controls.orgUnitId.disable();
      this.form.controls.jobId.disable();

      this.standardService.getById(id).subscribe((standard) => {
        this.form.patchValue({
          orgUnitId: standard.orgUnitId,
          jobId: standard.jobId,
          metricType: WORKLOAD_METRIC_TYPES.find((m) => m.name === standard.metricType)?.value ?? 1,
          workloadUnitsPerStaff: standard.workloadUnitsPerStaff,
          effectiveFrom: standard.effectiveFrom,
          effectiveTo: standard.effectiveTo ?? '',
        });
        this.isActive.set(standard.isActive);
      });
    }
  }

  protected onFacilityChange(facilityId: string | null): void {
    this.form.controls.orgUnitId.setValue(null);
    this.orgUnits.set([]);

    if (facilityId) {
      this.orgUnitService.list(facilityId, null, false, 1, 200).subscribe((page) => this.orgUnits.set([...page.items]));
    }
  }

  protected cancel(): void {
    this.router.navigate(['/staffing-standards']);
  }

  protected toggleActive(): void {
    if (!this.standardId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.standardService.setActive(this.standardId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'staffingStandards.toast.activated' : 'staffingStandards.toast.deactivated'));
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('staffingStandards.toast.updateStatusFailed'));
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    if (this.isEditMode()) {
      this.standardService
        .update({
          id: this.standardId as string,
          metricType: value.metricType,
          workloadUnitsPerStaff: value.workloadUnitsPerStaff,
          effectiveFrom: value.effectiveFrom,
          effectiveTo: value.effectiveTo || null,
        })
        .subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('staffingStandards.toast.updated'));
            this.router.navigate(['/staffing-standards']);
          },
          error: () => {
            this.toastService.error(this.translate.instant('staffingStandards.toast.saveFailed'));
            this.saving.set(false);
          },
        });
      return;
    }

    if (value.facilityId === null || value.orgUnitId === null || value.jobId === null) {
      return;
    }

    this.standardService
      .create(
        {
          orgUnitId: value.orgUnitId,
          jobId: value.jobId,
          metricType: value.metricType,
          workloadUnitsPerStaff: value.workloadUnitsPerStaff,
          effectiveFrom: value.effectiveFrom,
          effectiveTo: value.effectiveTo || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('staffingStandards.toast.created'));
          this.router.navigate(['/staffing-standards']);
        },
        error: () => {
          this.toastService.error(this.translate.instant('staffingStandards.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }
}
