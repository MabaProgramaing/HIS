import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TextareaModule } from 'primeng/textarea';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { JobFamily, JobGrade } from '../job-master-data/job-master-data.models';
import { JobMasterDataService } from '../job-master-data/job-master-data.service';
import { RISK_CLASSIFICATIONS } from './job.models';
import { JobService } from './job.service';

@Component({
  selector: 'his-hr-job-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TextareaModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="job-form">
        <h1>{{ (isEditMode() ? 'jobs.form.editTitle' : 'jobs.form.newTitle') | translate }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="job-form__card">
          <div class="job-form__section-title">{{ 'jobs.form.sectionIdentification' | translate }}</div>

          <div class="job-form__row">
            @if (!isEditMode()) {
              <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. ICU-RN" />
            }
            <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="ICU Registered Nurse" />
          </div>

          <div class="job-form__row">
            <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" placeholder="ممرض/ة العناية المركزة" />

            <label class="job-form__field" for="job-family">
              {{ 'jobs.form.jobFamily' | translate }} <span class="job-form__required" aria-hidden="true">*</span>
              <p-select
                inputId="job-family"
                formControlName="jobFamilyId"
                [options]="jobFamilies()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'jobs.form.selectJobFamily' | translate"
                fluid
              />
            </label>
          </div>

          <div class="job-form__section-title">{{ 'jobs.form.sectionClassification' | translate }}</div>

          <div class="job-form__row">
            <label class="job-form__field" for="job-grade">
              {{ 'jobs.form.jobGrade' | translate }}
              <p-select
                inputId="job-grade"
                formControlName="jobGradeId"
                [options]="jobGrades()"
                optionLabel="name"
                optionValue="id"
                [placeholder]="'jobs.form.noneOption' | translate"
                [showClear]="true"
                fluid
              />
            </label>

            <label class="job-form__field" for="job-risk">
              {{ 'jobs.form.riskClassification' | translate }}
              <p-select
                inputId="job-risk"
                formControlName="riskClassification"
                [options]="riskClassificationOptions()"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>
          </div>

          <div class="job-form__row">
            <gl-input [label]="'jobs.form.jobFunction' | translate" formControlName="jobFunction" placeholder="e.g. Clinical Care" />
            <gl-input [label]="'jobs.form.jobCategory' | translate" formControlName="jobCategory" placeholder="e.g. Clinical" />
          </div>

          <div class="job-form__row">
            <gl-input [label]="'jobs.form.jobLevel' | translate" formControlName="jobLevel" placeholder="e.g. L3" />
            <gl-input [label]="'jobs.form.careerLevel' | translate" formControlName="careerLevel" placeholder="e.g. Senior" />
          </div>

          <div class="job-form__row">
            <gl-input [label]="'jobs.form.minimumExperienceYears' | translate" formControlName="minimumExperienceYears" type="number" placeholder="2" />
          </div>

          <div class="job-form__section-title">{{ 'jobs.form.sectionRequirements' | translate }}</div>

          <label class="job-form__field job-form__field--full" for="job-requiredQualifications">
            {{ 'jobs.form.requiredQualifications' | translate }}
            <textarea pTextarea class="job-form__textarea" formControlName="requiredQualifications" rows="3" id="job-requiredQualifications"></textarea>
          </label>

          <label class="job-form__field job-form__field--full" for="job-requiredEducation">
            {{ 'jobs.form.requiredEducation' | translate }}
            <textarea pTextarea class="job-form__textarea" formControlName="requiredEducation" rows="2" id="job-requiredEducation"></textarea>
          </label>

          <label class="job-form__field job-form__field--full" for="job-requiredSkills">
            {{ 'jobs.form.requiredSkills' | translate }}
            <textarea pTextarea class="job-form__textarea" formControlName="requiredSkills" rows="3" id="job-requiredSkills"></textarea>
          </label>

          <div class="job-form__section-title">{{ 'jobs.form.sectionDescription' | translate }}</div>

          <label class="job-form__field job-form__field--full" for="job-description">
            {{ 'jobs.form.description' | translate }}
            <textarea pTextarea class="job-form__textarea" formControlName="description" rows="3" id="job-description"></textarea>
          </label>

          <label class="job-form__field job-form__field--full" for="job-responsibilities">
            {{ 'jobs.form.responsibilities' | translate }}
            <textarea pTextarea class="job-form__textarea" formControlName="responsibilities" rows="4" id="job-responsibilities"></textarea>
          </label>

          <label class="job-form__field job-form__field--full" for="job-workingConditions">
            {{ 'jobs.form.workingConditions' | translate }}
            <textarea pTextarea class="job-form__textarea" formControlName="workingConditions" rows="2" id="job-workingConditions"></textarea>
          </label>

          <label class="job-form__field job-form__field--full" for="job-physicalRequirements">
            {{ 'jobs.form.physicalRequirements' | translate }}
            <textarea pTextarea class="job-form__textarea" formControlName="physicalRequirements" rows="2" id="job-physicalRequirements"></textarea>
          </label>

          <div class="job-form__actions">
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
  styleUrl: './job-form.page.scss',
})
export class JobFormPage {
  private readonly jobService = inject(JobService);
  private readonly jobMasterDataService = inject(JobMasterDataService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly riskClassificationOptions = computed(() => {
    this.translate.currentLang();
    return RISK_CLASSIFICATIONS.map((r) => ({ value: r.value, label: this.translate.instant(`jobs.riskClassifications.${r.translationKey}`) }));
  });
  protected readonly jobFamilies = signal<JobFamily[]>([]);
  protected readonly jobGrades = signal<JobGrade[]>([]);
  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly isActive = signal(true);
  protected readonly togglingActive = signal(false);

  private jobId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    jobFamilyId: [null as string | null, Validators.required],
    jobGradeId: [null as string | null],
    jobFunction: [''],
    jobCategory: [''],
    jobLevel: [''],
    careerLevel: [''],
    minimumExperienceYears: [null as number | null],
    requiredQualifications: [''],
    requiredEducation: [''],
    requiredSkills: [''],
    description: [''],
    responsibilities: [''],
    workingConditions: [''],
    physicalRequirements: [''],
    riskClassification: [0],
  });

  constructor() {
    this.jobMasterDataService.listJobFamilies().subscribe((families) => this.jobFamilies.set(families));
    this.jobMasterDataService.listJobGrades().subscribe((grades) => this.jobGrades.set(grades));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.jobId = id;
      this.isEditMode.set(true);
      this.form.controls.code.disable();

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
          riskClassification: RISK_CLASSIFICATIONS.find((r) => r.name === job.riskClassification)?.value ?? 0,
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
      riskClassification: value.riskClassification,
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
