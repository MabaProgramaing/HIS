import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TextareaModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="job-form">
        <h1>{{ isEditMode() ? 'Edit Job' : 'New Job' }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()" class="job-form__card">
          <div class="job-form__section-title">Identification</div>

          <div class="job-form__row">
            @if (!isEditMode()) {
              <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. ICU-RN" />
            }
            <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="ICU Registered Nurse" />
          </div>

          <div class="job-form__row">
            <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" placeholder="ممرض/ة العناية المركزة" />

            <label class="job-form__field" for="job-family">
              Job Family <span class="job-form__required" aria-hidden="true">*</span>
              <p-select
                inputId="job-family"
                formControlName="jobFamilyId"
                [options]="jobFamilies()"
                optionLabel="name"
                optionValue="id"
                placeholder="Select job family..."
                fluid
              />
            </label>
          </div>

          <div class="job-form__section-title">Classification</div>

          <div class="job-form__row">
            <label class="job-form__field" for="job-grade">
              Job Grade
              <p-select
                inputId="job-grade"
                formControlName="jobGradeId"
                [options]="jobGrades()"
                optionLabel="name"
                optionValue="id"
                placeholder="— (none)"
                [showClear]="true"
                fluid
              />
            </label>

            <label class="job-form__field" for="job-risk">
              Risk Classification
              <p-select
                inputId="job-risk"
                formControlName="riskClassification"
                [options]="riskClassifications"
                optionLabel="label"
                optionValue="value"
                fluid
              />
            </label>
          </div>

          <div class="job-form__row">
            <gl-input label="Job Function" formControlName="jobFunction" placeholder="e.g. Clinical Care" />
            <gl-input label="Job Category" formControlName="jobCategory" placeholder="e.g. Clinical" />
          </div>

          <div class="job-form__row">
            <gl-input label="Job Level" formControlName="jobLevel" placeholder="e.g. L3" />
            <gl-input label="Career Level" formControlName="careerLevel" placeholder="e.g. Senior" />
          </div>

          <div class="job-form__row">
            <gl-input label="Minimum Experience (years)" formControlName="minimumExperienceYears" type="number" placeholder="2" />
          </div>

          <div class="job-form__section-title">Requirements</div>

          <label class="job-form__field job-form__field--full" for="job-requiredQualifications">
            Required Qualifications
            <textarea pTextarea class="job-form__textarea" formControlName="requiredQualifications" rows="3" id="job-requiredQualifications"></textarea>
          </label>

          <label class="job-form__field job-form__field--full" for="job-requiredEducation">
            Required Education
            <textarea pTextarea class="job-form__textarea" formControlName="requiredEducation" rows="2" id="job-requiredEducation"></textarea>
          </label>

          <label class="job-form__field job-form__field--full" for="job-requiredSkills">
            Required Skills
            <textarea pTextarea class="job-form__textarea" formControlName="requiredSkills" rows="3" id="job-requiredSkills"></textarea>
          </label>

          <div class="job-form__section-title">Description</div>

          <label class="job-form__field job-form__field--full" for="job-description">
            Description
            <textarea pTextarea class="job-form__textarea" formControlName="description" rows="3" id="job-description"></textarea>
          </label>

          <label class="job-form__field job-form__field--full" for="job-responsibilities">
            Responsibilities
            <textarea pTextarea class="job-form__textarea" formControlName="responsibilities" rows="4" id="job-responsibilities"></textarea>
          </label>

          <label class="job-form__field job-form__field--full" for="job-workingConditions">
            Working Conditions
            <textarea pTextarea class="job-form__textarea" formControlName="workingConditions" rows="2" id="job-workingConditions"></textarea>
          </label>

          <label class="job-form__field job-form__field--full" for="job-physicalRequirements">
            Physical Requirements
            <textarea pTextarea class="job-form__textarea" formControlName="physicalRequirements" rows="2" id="job-physicalRequirements"></textarea>
          </label>

          <div class="job-form__actions">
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
  styleUrl: './job-form.page.scss',
})
export class JobFormPage {
  private readonly jobService = inject(JobService);
  private readonly jobMasterDataService = inject(JobMasterDataService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly riskClassifications = [...RISK_CLASSIFICATIONS];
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
          riskClassification: this.riskClassifications.find((r) => r.name === job.riskClassification)?.value ?? 0,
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
        this.toastService.success(nextActive ? 'Job activated.' : 'Job deactivated.');
        this.togglingActive.set(false);
      },
      error: () => {
        this.toastService.error('Failed to update job status.');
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
        this.toastService.success(this.isEditMode() ? 'Job updated.' : 'Job created.');
        this.router.navigate(['/jobs']);
      },
      error: () => {
        this.toastService.error('Failed to save job.');
        this.saving.set(false);
      },
    });
  }
}
