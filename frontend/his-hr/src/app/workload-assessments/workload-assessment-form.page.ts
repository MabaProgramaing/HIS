import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { OrgUnit } from '../org-units/org-unit.models';
import { OrgUnitService } from '../org-units/org-unit.service';
import { WORKLOAD_ASSESSMENT_METRIC_FIELDS, WorkloadAssessmentMetrics } from './workload-assessment.models';
import { WorkloadAssessmentService } from './workload-assessment.service';

type MetricFormValue = Record<(typeof WORKLOAD_ASSESSMENT_METRIC_FIELDS)[number]['key'], number | null>;

@Component({
  selector: 'his-hr-workload-assessment-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="we-form">
        <h1>{{ (isEditMode() ? 'workloadAssessments.form.editTitle' : 'workloadAssessments.form.newTitle') | translate }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="we-form__card">
          @if (!isEditMode()) {
            <div class="we-form__row">
              <label class="we-form__field" for="wa-facility">
                {{ 'common.facility' | translate }} <span class="we-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="wa-facility"
                  formControlName="facilityId"
                  [options]="facilities()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'workloadAssessments.form.selectFacility' | translate"
                  fluid
                />
              </label>

              <label class="we-form__field" for="wa-org-unit">
                {{ 'workloadAssessments.form.orgUnit' | translate }} <span class="we-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="wa-org-unit"
                  formControlName="orgUnitId"
                  [options]="orgUnits()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'workloadAssessments.form.selectOrgUnit' | translate"
                  fluid
                />
              </label>
            </div>

            <div class="we-form__row">
              <gl-input type="date" [label]="'workloadAssessments.form.periodStart' | translate" formControlName="periodStart" [required]="true" placeholder="YYYY-MM-DD" />
              <gl-input type="date" [label]="'workloadAssessments.form.periodEnd' | translate" formControlName="periodEnd" [required]="true" placeholder="YYYY-MM-DD" />
            </div>
          }

          <p class="we-form__hint">{{ 'workloadAssessments.form.hint' | translate }}</p>

          <div class="we-form__row">
            @for (field of metricFields(); track field.key) {
              <gl-input [label]="field.label" [formControlName]="field.key" type="number" />
            }
          </div>

          <div class="we-form__row">
            <gl-input [label]="'workloadAssessments.form.notes' | translate" formControlName="notes" placeholder="optional" />
          </div>

          <div class="we-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './workload-assessment-form.page.scss',
})
export class WorkloadAssessmentFormPage {
  private readonly assessmentService = inject(WorkloadAssessmentService);
  private readonly facilityService = inject(FacilityService);
  private readonly orgUnitService = inject(OrgUnitService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly metricFields = computed(() => {
    this.translate.currentLang();
    return WORKLOAD_ASSESSMENT_METRIC_FIELDS.map((f) => ({ key: f.key, label: this.translate.instant(`workloadAssessments.metricFields.${f.translationKey}`) }));
  });

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);

  private assessmentId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null, Validators.required],
    orgUnitId: [null as string | null, Validators.required],
    periodStart: ['', Validators.required],
    periodEnd: ['', Validators.required],
    patientVolume: [null as number | null],
    bedOccupancy: [null as number | null],
    admissions: [null as number | null],
    erVisits: [null as number | null],
    surgeries: [null as number | null],
    procedures: [null as number | null],
    labTests: [null as number | null],
    imagingStudies: [null as number | null],
    nursingHours: [null as number | null],
    patientAcuityScore: [null as number | null],
    serviceDemandIndex: [null as number | null],
    notes: [''],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));

    this.form.controls.facilityId.valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.assessmentId = id;
      this.isEditMode.set(true);
      this.form.controls.facilityId.disable();
      this.form.controls.orgUnitId.disable();
      this.form.controls.periodStart.disable();
      this.form.controls.periodEnd.disable();

      this.assessmentService.getById(id).subscribe((assessment) => {
        this.form.patchValue({
          orgUnitId: assessment.orgUnitId,
          periodStart: assessment.periodStart,
          periodEnd: assessment.periodEnd,
          patientVolume: assessment.patientVolume,
          bedOccupancy: assessment.bedOccupancy,
          admissions: assessment.admissions,
          erVisits: assessment.erVisits,
          surgeries: assessment.surgeries,
          procedures: assessment.procedures,
          labTests: assessment.labTests,
          imagingStudies: assessment.imagingStudies,
          nursingHours: assessment.nursingHours,
          patientAcuityScore: assessment.patientAcuityScore,
          serviceDemandIndex: assessment.serviceDemandIndex,
          notes: assessment.notes ?? '',
        });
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
    this.router.navigate(['/workload-assessments']);
  }

  private metricsFromForm(value: MetricFormValue): WorkloadAssessmentMetrics {
    return {
      patientVolume: value.patientVolume,
      bedOccupancy: value.bedOccupancy,
      admissions: value.admissions,
      erVisits: value.erVisits,
      surgeries: value.surgeries,
      procedures: value.procedures,
      labTests: value.labTests,
      imagingStudies: value.imagingStudies,
      nursingHours: value.nursingHours,
      patientAcuityScore: value.patientAcuityScore,
      serviceDemandIndex: value.serviceDemandIndex,
    };
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    if (this.isEditMode()) {
      this.assessmentService
        .update({
          id: this.assessmentId as string,
          ...this.metricsFromForm(value),
          notes: value.notes || null,
        })
        .subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('workloadAssessments.toast.updated'));
            this.router.navigate(['/workload-assessments']);
          },
          error: () => {
            this.toastService.error(this.translate.instant('workloadAssessments.toast.saveFailed'));
            this.saving.set(false);
          },
        });
      return;
    }

    if (value.facilityId === null || value.orgUnitId === null) {
      return;
    }

    this.assessmentService
      .create(
        {
          orgUnitId: value.orgUnitId,
          periodStart: value.periodStart,
          periodEnd: value.periodEnd,
          ...this.metricsFromForm(value),
          notes: value.notes || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('workloadAssessments.toast.created'));
          this.router.navigate(['/workload-assessments']);
        },
        error: () => {
          this.toastService.error(this.translate.instant('workloadAssessments.toast.saveFailed'));
          this.saving.set(false);
        },
      });
  }
}
