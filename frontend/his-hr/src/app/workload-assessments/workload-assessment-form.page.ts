import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="we-form">
        <h1>{{ (isEditMode() ? 'workloadAssessments.form.editTitle' : 'workloadAssessments.form.newTitle') | translate }}</h1>

        <form (ngSubmit)="save()" class="we-form__card">
          @if (!isEditMode()) {
            <pf-dynamic-form [definition]="contextDefinition()" [form]="form" />
          }

          <p class="we-form__hint">{{ 'workloadAssessments.form.hint' | translate }}</p>

          <pf-dynamic-form [definition]="metricsDefinition()" [form]="form" />
          <pf-dynamic-form [definition]="notesDefinition()" [form]="form" />

          <div class="we-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            <gl-button [loading]="saving()" [disabled]="!formState.valid()" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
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
  private readonly translate = inject(TranslateService);

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly orgUnits = signal<OrgUnit[]>([]);
  protected readonly orgUnitFieldOptions = computed<readonly FieldOption[]>(() => this.orgUnits().map((u) => ({ id: u.id, label: u.name })));
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);

  private assessmentId: string | null = null;

  private static readonly CONTEXT_FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select', required: true },
    { key: 'orgUnitId', fieldType: 'select', required: true },
    { key: 'periodStart', fieldType: 'date', required: true },
    { key: 'periodEnd', fieldType: 'date', required: true },
  ];
  private static readonly METRIC_FIELDS: readonly FieldDefinition[] = WORKLOAD_ASSESSMENT_METRIC_FIELDS.map((f) => ({ key: f.key, fieldType: 'number' }));
  private static readonly NOTES_FIELD: FieldDefinition = { key: 'notes', fieldType: 'textarea' };

  protected readonly form = buildFormGroup({
    id: 'workload-assessment',
    fields: [...WorkloadAssessmentFormPage.CONTEXT_FIELDS, ...WorkloadAssessmentFormPage.METRIC_FIELDS, WorkloadAssessmentFormPage.NOTES_FIELD],
  });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly contextDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'workload-assessment-context',
      fields: [
        { ...WorkloadAssessmentFormPage.CONTEXT_FIELDS[0], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), placeholder: this.translate.instant('workloadAssessments.form.selectFacility') } },
        { ...WorkloadAssessmentFormPage.CONTEXT_FIELDS[1], label: this.translate.instant('workloadAssessments.form.orgUnit'), props: { options: this.orgUnitFieldOptions(), placeholder: this.translate.instant('workloadAssessments.form.selectOrgUnit') } },
        { ...WorkloadAssessmentFormPage.CONTEXT_FIELDS[2], label: this.translate.instant('workloadAssessments.form.periodStart') },
        { ...WorkloadAssessmentFormPage.CONTEXT_FIELDS[3], label: this.translate.instant('workloadAssessments.form.periodEnd') },
      ],
    };
  });

  protected readonly metricsDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'workload-assessment-metrics',
      fields: WorkloadAssessmentFormPage.METRIC_FIELDS.map((field, i) => ({ ...field, label: this.translate.instant(`workloadAssessments.metricFields.${WORKLOAD_ASSESSMENT_METRIC_FIELDS[i].translationKey}`) })),
    };
  });

  protected readonly notesDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return { id: 'workload-assessment-notes', fields: [{ ...WorkloadAssessmentFormPage.NOTES_FIELD, label: this.translate.instant('workloadAssessments.form.notes'), props: { placeholder: 'optional' } }] };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));

    this.form.controls['facilityId'].valueChanges.subscribe((facilityId) => this.onFacilityChange(facilityId as string | null));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.assessmentId = id;
      this.isEditMode.set(true);
      this.form.controls['facilityId'].disable();
      this.form.controls['orgUnitId'].disable();
      this.form.controls['periodStart'].disable();
      this.form.controls['periodEnd'].disable();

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
    this.form.controls['orgUnitId'].setValue(null);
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
