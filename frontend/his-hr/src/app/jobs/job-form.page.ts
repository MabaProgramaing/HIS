import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { JobFamily, JobGrade } from '../job-master-data/job-master-data.models';
import { JobMasterDataService } from '../job-master-data/job-master-data.service';
import { RISK_CLASSIFICATIONS } from './job.models';
import { JobService } from './job.service';

@Component({
  selector: 'his-hr-job-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="job-form">
        <h1>{{ (isEditMode() ? 'jobs.form.editTitle' : 'jobs.form.newTitle') | translate }}</h1>

        <form (ngSubmit)="save()" class="job-form__card">
          <div class="job-form__section-title">{{ 'jobs.form.sectionIdentification' | translate }}</div>
          <pf-dynamic-form [definition]="identificationDefinition()" [form]="form" />

          <div class="job-form__section-title">{{ 'jobs.form.sectionClassification' | translate }}</div>
          <pf-dynamic-form [definition]="classificationDefinition()" [form]="form" />

          <div class="job-form__section-title">{{ 'jobs.form.sectionRequirements' | translate }}</div>
          <pf-dynamic-form [definition]="requirementsDefinition()" [form]="form" />

          <div class="job-form__section-title">{{ 'jobs.form.sectionDescription' | translate }}</div>
          <pf-dynamic-form [definition]="descriptionDefinition()" [form]="form" />

          <div class="job-form__actions">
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
  styleUrl: './job-form.page.scss',
})
export class JobFormPage {
  private readonly jobService = inject(JobService);
  private readonly jobMasterDataService = inject(JobMasterDataService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly riskClassificationOptions = computed(() => {
    this.translate.currentLang();
    return RISK_CLASSIFICATIONS.map((r) => ({ value: r.value, label: this.translate.instant(`jobs.riskClassifications.${r.translationKey}`) }));
  });
  protected readonly riskClassificationFieldOptions = computed<readonly FieldOption[]>(() => this.riskClassificationOptions().map((r) => ({ id: String(r.value), label: r.label })));
  protected readonly jobFamilies = signal<JobFamily[]>([]);
  protected readonly jobFamilyFieldOptions = computed<readonly FieldOption[]>(() => this.jobFamilies().map((f) => ({ id: f.id, label: f.name })));
  protected readonly jobGrades = signal<JobGrade[]>([]);
  protected readonly jobGradeFieldOptions = computed<readonly FieldOption[]>(() => this.jobGrades().map((g) => ({ id: g.id, label: g.name })));
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private jobId: string | null = null;

  private static readonly CODE_FIELD: FieldDefinition = { key: 'code', fieldType: 'text', required: true };
  private static readonly IDENTIFICATION_FIELDS: readonly FieldDefinition[] = [
    { key: 'name', fieldType: 'text', required: true },
    { key: 'arabicName', fieldType: 'text', props: { dir: 'rtl' } },
    { key: 'jobFamilyId', fieldType: 'select', required: true },
  ];
  private static readonly CLASSIFICATION_FIELDS: readonly FieldDefinition[] = [
    { key: 'jobGradeId', fieldType: 'select' },
    { key: 'riskClassification', fieldType: 'select' },
    { key: 'jobFunction', fieldType: 'text' },
    { key: 'jobCategory', fieldType: 'text' },
    { key: 'jobLevel', fieldType: 'text' },
    { key: 'careerLevel', fieldType: 'text' },
    { key: 'minimumExperienceYears', fieldType: 'number' },
  ];
  private static readonly REQUIREMENTS_FIELDS: readonly FieldDefinition[] = [
    { key: 'requiredQualifications', fieldType: 'textarea' },
    { key: 'requiredEducation', fieldType: 'textarea' },
    { key: 'requiredSkills', fieldType: 'textarea' },
  ];
  private static readonly DESCRIPTION_FIELDS: readonly FieldDefinition[] = [
    { key: 'description', fieldType: 'textarea' },
    { key: 'responsibilities', fieldType: 'textarea' },
    { key: 'workingConditions', fieldType: 'textarea' },
    { key: 'physicalRequirements', fieldType: 'textarea' },
  ];

  protected readonly form = buildFormGroup(
    {
      id: 'job-form',
      fields: [
        JobFormPage.CODE_FIELD,
        ...JobFormPage.IDENTIFICATION_FIELDS,
        ...JobFormPage.CLASSIFICATION_FIELDS,
        ...JobFormPage.REQUIREMENTS_FIELDS,
        ...JobFormPage.DESCRIPTION_FIELDS,
      ],
    },
    { riskClassification: '0' },
  );
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly identificationDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fields: FieldDefinition[] = [];

    if (!this.isEditMode()) {
      fields.push({ ...JobFormPage.CODE_FIELD, label: this.translate.instant('common.code'), props: { placeholder: 'e.g. ICU-RN' } });
    }

    fields.push(
      { ...JobFormPage.IDENTIFICATION_FIELDS[0], label: this.translate.instant('common.nameEnglish'), props: { placeholder: 'ICU Registered Nurse' } },
      { ...JobFormPage.IDENTIFICATION_FIELDS[1], label: this.translate.instant('common.nameArabic'), props: { dir: 'rtl', placeholder: 'ممرض/ة العناية المركزة' } },
      { ...JobFormPage.IDENTIFICATION_FIELDS[2], label: this.translate.instant('jobs.form.jobFamily'), props: { options: this.jobFamilyFieldOptions(), placeholder: this.translate.instant('jobs.form.selectJobFamily') } },
    );

    return { id: 'job-identification', fields };
  });

  protected readonly classificationDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'job-classification',
      fields: [
        { ...JobFormPage.CLASSIFICATION_FIELDS[0], label: this.translate.instant('jobs.form.jobGrade'), props: { options: this.jobGradeFieldOptions(), showClear: true, placeholder: this.translate.instant('jobs.form.noneOption') } },
        { ...JobFormPage.CLASSIFICATION_FIELDS[1], label: this.translate.instant('jobs.form.riskClassification'), props: { options: this.riskClassificationFieldOptions() } },
        { ...JobFormPage.CLASSIFICATION_FIELDS[2], label: this.translate.instant('jobs.form.jobFunction'), props: { placeholder: 'e.g. Clinical Care' } },
        { ...JobFormPage.CLASSIFICATION_FIELDS[3], label: this.translate.instant('jobs.form.jobCategory'), props: { placeholder: 'e.g. Clinical' } },
        { ...JobFormPage.CLASSIFICATION_FIELDS[4], label: this.translate.instant('jobs.form.jobLevel'), props: { placeholder: 'e.g. L3' } },
        { ...JobFormPage.CLASSIFICATION_FIELDS[5], label: this.translate.instant('jobs.form.careerLevel'), props: { placeholder: 'e.g. Senior' } },
        { ...JobFormPage.CLASSIFICATION_FIELDS[6], label: this.translate.instant('jobs.form.minimumExperienceYears'), props: { placeholder: '2' } },
      ],
    };
  });

  protected readonly requirementsDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'job-requirements',
      fields: [
        { ...JobFormPage.REQUIREMENTS_FIELDS[0], label: this.translate.instant('jobs.form.requiredQualifications'), props: { rows: 3 } },
        { ...JobFormPage.REQUIREMENTS_FIELDS[1], label: this.translate.instant('jobs.form.requiredEducation'), props: { rows: 2 } },
        { ...JobFormPage.REQUIREMENTS_FIELDS[2], label: this.translate.instant('jobs.form.requiredSkills'), props: { rows: 3 } },
      ],
    };
  });

  protected readonly descriptionDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'job-description',
      fields: [
        { ...JobFormPage.DESCRIPTION_FIELDS[0], label: this.translate.instant('jobs.form.description'), props: { rows: 3 } },
        { ...JobFormPage.DESCRIPTION_FIELDS[1], label: this.translate.instant('jobs.form.responsibilities'), props: { rows: 4 } },
        { ...JobFormPage.DESCRIPTION_FIELDS[2], label: this.translate.instant('jobs.form.workingConditions'), props: { rows: 2 } },
        { ...JobFormPage.DESCRIPTION_FIELDS[3], label: this.translate.instant('jobs.form.physicalRequirements'), props: { rows: 2 } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.jobMasterDataService.listJobFamilies().subscribe((families) => this.jobFamilies.set(families));
    this.jobMasterDataService.listJobGrades().subscribe((grades) => this.jobGrades.set(grades));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.jobId = id;
      this.isEditMode.set(true);
      this.form.controls['code'].disable();

      this.jobService.getById(id).subscribe((job) => {
        this.form.patchValue({
          code: job.code,
          name: job.name,
          arabicName: job.arabicName ?? '',
          jobFamilyId: job.jobFamilyId,
          jobGradeId: job.jobGradeId,
          jobFunction: job.jobFunction ?? '',
          jobCategory: job.jobCategory ?? '',
          jobLevel: job.jobLevel ?? '',
          careerLevel: job.careerLevel ?? '',
          minimumExperienceYears: job.minimumExperienceYears,
          requiredQualifications: job.requiredQualifications ?? '',
          requiredEducation: job.requiredEducation ?? '',
          requiredSkills: job.requiredSkills ?? '',
          description: job.description ?? '',
          responsibilities: job.responsibilities ?? '',
          workingConditions: job.workingConditions ?? '',
          physicalRequirements: job.physicalRequirements ?? '',
          riskClassification: String(RISK_CLASSIFICATIONS.find((r) => r.name === job.riskClassification)?.value ?? 0),
        });
        this.isActive.set(job.isActive);
      });
    }
  }

  protected cancel(): void {
    this.router.navigate(['/jobs']);
  }

  protected toggleActive(): void {
    if (!this.jobId) {
      return;
    }

    const nextActive = !this.isActive();
    this.togglingActive.set(true);

    this.jobService.setActive(this.jobId, nextActive).subscribe({
      next: () => {
        this.isActive.set(nextActive);
        this.toastService.success(this.translate.instant(nextActive ? 'jobs.toast.activated' : 'jobs.toast.deactivated'));
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('jobs.toast.updateStatusFailed'));
        this.togglingActive.set(false);
      },
    });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.jobFamilyId === null) {
      return;
    }

    this.saving.set(true);

    const payload = {
      name: value.name,
      jobFamilyId: value.jobFamilyId,
      jobGradeId: value.jobGradeId,
      arabicName: value.arabicName || null,
      jobFunction: value.jobFunction || null,
      jobCategory: value.jobCategory || null,
      jobLevel: value.jobLevel || null,
      careerLevel: value.careerLevel || null,
      description: value.description || null,
      responsibilities: value.responsibilities || null,
      requiredQualifications: value.requiredQualifications || null,
      requiredEducation: value.requiredEducation || null,
      minimumExperienceYears: value.minimumExperienceYears,
      requiredSkills: value.requiredSkills || null,
      workingConditions: value.workingConditions || null,
      physicalRequirements: value.physicalRequirements || null,
      riskClassification: Number(value.riskClassification),
    };

    const request$: Observable<unknown> = this.isEditMode()
      ? this.jobService.update(this.jobId as string, payload)
      : this.jobService.create({ code: value.code, ...payload }, crypto.randomUUID());

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(this.isEditMode() ? 'jobs.toast.updated' : 'jobs.toast.created'));
        this.router.navigate(['/jobs']);
      },
      error: () => {
        this.toastService.error(this.translate.instant('jobs.toast.saveFailed'));
        this.saving.set(false);
      },
    });
  }
}
