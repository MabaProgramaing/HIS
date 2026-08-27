import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import {
  CANDIDATE_DOCUMENT_TYPES,
  CandidateDetail,
  CandidateDocument,
  CandidateEducation,
  CandidateEmploymentHistory,
  GENDERS,
  RECRUITMENT_SOURCES,
} from './candidate.models';
import { CandidateService } from './candidate.service';

@Component({
  selector: 'his-hr-candidate-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    HrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ isEditMode() ? candidateName() : 'New Candidate' }}</h1>

        @if (isEditMode()) {
          <div class="contract-form__status-bar">
            <span>{{ candidateNumber() }} &middot; Status: <strong>{{ isBlacklisted() ? 'Blacklisted' : 'Active' }}</strong></span>
            <div class="contract-form__status-actions">
              @if (isBlacklisted()) {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="unblacklist()">Remove Blacklist</gl-button>
              } @else {
                <gl-input label="Blacklist reason" [(ngModel)]="blacklistReasonInput" [ngModelOptions]="{ standalone: true }" />
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="blacklist()">Blacklist</gl-button>
              }
            </div>
          </div>
        }

        <form [formGroup]="form" (ngSubmit)="save()" class="contract-form__card">
          <div class="contract-form__section-title">Personal Information</div>

          <div class="contract-form__row">
            <gl-input label="First Name" formControlName="firstName" [required]="true" />
            <gl-input label="Last Name" formControlName="lastName" [required]="true" />
          </div>
          <div class="contract-form__row">
            <gl-input label="Middle Name" formControlName="middleName" />
            <label class="contract-form__field" for="candidate-gender">
              Gender
              <p-select
                inputId="candidate-gender"
                formControlName="gender"
                [options]="genders"
                optionLabel="label"
                optionValue="value"
                placeholder="— (unspecified)"
                [showClear]="true"
                fluid
              />
            </label>
          </div>
          <div class="contract-form__row">
            <gl-input label="Email" type="text" formControlName="email" [required]="true" />
            <gl-input label="Phone" formControlName="phone" />
          </div>
          <div class="contract-form__row">
            <gl-input label="Date of Birth" type="date" placeholder="YYYY-MM-DD" formControlName="dateOfBirth" />
            <gl-input label="Nationality" formControlName="nationality" />
          </div>
          <div class="contract-form__row">
            <gl-input label="National ID" formControlName="nationalId" />
            <gl-input label="Passport Number" formControlName="passportNumber" />
          </div>

          <div class="contract-form__section-title">Current Situation</div>

          <div class="contract-form__row">
            <gl-input label="Current Employer" formControlName="currentEmployer" />
            <gl-input label="Current Job Title" formControlName="currentJobTitle" />
          </div>
          <div class="contract-form__row">
            <gl-input label="Current Salary" type="number" formControlName="currentSalary" />
            <gl-input label="Expected Salary" type="number" formControlName="expectedSalary" />
          </div>
          <div class="contract-form__row">
            <gl-input label="Notice Period (days)" type="number" formControlName="noticePeriodDays" />
            <gl-input label="Availability Date" type="date" placeholder="YYYY-MM-DD" formControlName="availabilityDate" />
          </div>

          <div class="contract-form__section-title">Profile</div>

          <gl-input label="Specialty" formControlName="specialty" />
          <gl-input label="Skills Summary" formControlName="skillsSummary" />
          <gl-input label="Licenses Summary" formControlName="licensesSummary" />
          <gl-input label="Certifications Summary" formControlName="certificationsSummary" />
          <gl-input label="Notes" formControlName="notes" />

          @if (!isEditMode()) {
            <div class="contract-form__section-title">Source</div>
            <div class="contract-form__row">
              <label class="contract-form__field" for="candidate-source">
                Recruitment Source <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="candidate-source"
                  formControlName="recruitmentSource"
                  [options]="sources"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              @if (form.controls.recruitmentSource.value === 2) {
                <label class="contract-form__field" for="candidate-referred-by">
                  Referred By <span class="contract-form__required" aria-hidden="true">*</span>
                  <p-select
                    inputId="candidate-referred-by"
                    formControlName="referredByEmployeeId"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    placeholder="Select employee..."
                    [filter]="true"
                    fluid
                  />
                </label>
              }
            </div>
          }

          <div class="contract-form__actions">
            <gl-button variant="secondary" type="button" (pressed)="cancel()">Cancel</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
          </div>
        </form>

        @if (isEditMode()) {
          <section class="contract-form__card">
            <div class="contract-form__section-title">Education</div>

            @if (education().length === 0) {
              <p class="candidate-form__empty">No education records yet.</p>
            } @else {
              <div class="candidate-form__list">
                @for (edu of education(); track edu.id) {
                  <div class="candidate-form__list-item">
                    <span>{{ edu.degree }} — {{ edu.institution }}</span>
                    <span>{{ edu.startYear ?? '?' }}–{{ edu.endYear ?? '?' }}</span>
                  </div>
                }
              </div>
            }

            <form [formGroup]="educationForm" (ngSubmit)="addEducation()" class="candidate-form__inline-form">
              <div class="contract-form__row">
                <gl-input label="Institution" formControlName="institution" [required]="true" />
                <gl-input label="Degree" formControlName="degree" [required]="true" />
              </div>
              <div class="contract-form__row">
                <gl-input label="Field of Study" formControlName="fieldOfStudy" />
                <gl-input label="Grade / GPA" formControlName="gradeOrGpa" />
              </div>
              <div class="contract-form__row">
                <gl-input label="Start Year" type="number" formControlName="startYear" />
                <gl-input label="End Year" type="number" formControlName="endYear" />
              </div>
              <gl-button type="button" variant="secondary" [loading]="addingEducation()" [disabled]="educationForm.invalid" (pressed)="addEducation()">
                + Add Education
              </gl-button>
            </form>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Employment History</div>

            @if (employmentHistory().length === 0) {
              <p class="candidate-form__empty">No employment history yet.</p>
            } @else {
              <div class="candidate-form__list">
                @for (h of employmentHistory(); track h.id) {
                  <div class="candidate-form__list-item">
                    <span>{{ h.jobTitle }} — {{ h.employerName }}</span>
                    <span>{{ h.startDate }} – {{ h.isCurrent ? 'present' : (h.endDate ?? '?') }}</span>
                  </div>
                }
              </div>
            }

            <form [formGroup]="historyForm" (ngSubmit)="addHistory()" class="candidate-form__inline-form">
              <div class="contract-form__row">
                <gl-input label="Employer" formControlName="employerName" [required]="true" />
                <gl-input label="Job Title" formControlName="jobTitle" [required]="true" />
              </div>
              <div class="contract-form__row">
                <gl-input label="Start Date" type="date" placeholder="YYYY-MM-DD" formControlName="startDate" [required]="true" />
                <gl-input label="End Date" type="date" placeholder="YYYY-MM-DD (blank if current)" formControlName="endDate" />
              </div>
              <label class="contract-form__field" for="candidate-history-current">
                <p-checkbox inputId="candidate-history-current" [binary]="true" formControlName="isCurrent" />
                Current role
              </label>
              <gl-input label="Responsibilities" formControlName="responsibilities" />
              <gl-button type="button" variant="secondary" [loading]="addingHistory()" [disabled]="historyForm.invalid" (pressed)="addHistory()">
                + Add Employment History
              </gl-button>
            </form>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">Documents</div>

            @if (documents().length === 0) {
              <p class="candidate-form__empty">No documents uploaded yet.</p>
            } @else {
              <div class="candidate-form__list">
                @for (doc of documents(); track doc.id) {
                  <div class="candidate-form__list-item">
                    <span>{{ doc.documentType }} — {{ doc.fileName }}</span>
                    <gl-button type="button" variant="ghost" (pressed)="download(doc)">Download</gl-button>
                  </div>
                }
              </div>

              <div class="contract-form__actions">
                <gl-button type="button" variant="secondary" [loading]="extractingCv()" (pressed)="extractFromCv()">
                  Extract Skills from CV with AI
                </gl-button>
              </div>
            }

            <div class="candidate-form__inline-form">
              <label class="contract-form__field" for="candidate-document-type">
                Document Type
                <p-select
                  inputId="candidate-document-type"
                  [(ngModel)]="uploadDocumentType"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="documentTypes"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <label class="contract-form__field">
                File
                <input type="file" class="candidate-form__file-input" (change)="onFileSelected($event)" />
              </label>
              <gl-button type="button" variant="secondary" [loading]="uploading()" [disabled]="!selectedFile()" (pressed)="uploadDocument()">
                Upload
              </gl-button>
            </div>
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './candidate-form.page.scss',
})
export class CandidateFormPage {
  private readonly candidateService = inject(CandidateService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly genders = [...GENDERS];
  protected readonly sources = [...RECRUITMENT_SOURCES];
  protected readonly documentTypes = [...CANDIDATE_DOCUMENT_TYPES];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly education = signal<CandidateEducation[]>([]);
  protected readonly employmentHistory = signal<CandidateEmploymentHistory[]>([]);
  protected readonly documents = signal<CandidateDocument[]>([]);
  protected readonly extractingCv = signal(false);
  protected readonly saving = signal(false);
  protected readonly actionLoading = signal(false);
  protected readonly addingEducation = signal(false);
  protected readonly addingHistory = signal(false);
  protected readonly uploading = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly candidateNumber = signal('');
  protected readonly candidateName = signal('');
  protected readonly isBlacklisted = signal(false);
  protected readonly selectedFile = signal<File | null>(null);

  protected uploadDocumentType = 1;
  protected blacklistReasonInput = '';

  private candidateId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    middleName: [null as string | null],
    gender: [null as number | null],
    email: ['', Validators.required],
    phone: [null as string | null],
    dateOfBirth: [null as string | null],
    nationality: [null as string | null],
    nationalId: [null as string | null],
    passportNumber: [null as string | null],
    currentEmployer: [null as string | null],
    currentJobTitle: [null as string | null],
    currentSalary: [null as number | null],
    expectedSalary: [null as number | null],
    noticePeriodDays: [null as number | null],
    availabilityDate: [null as string | null],
    specialty: [null as string | null],
    skillsSummary: [null as string | null],
    licensesSummary: [null as string | null],
    certificationsSummary: [null as string | null],
    notes: [null as string | null],
    recruitmentSource: [1, Validators.required],
    referredByEmployeeId: [null as string | null],
  });

  protected readonly educationForm = this.formBuilder.nonNullable.group({
    institution: ['', Validators.required],
    degree: ['', Validators.required],
    fieldOfStudy: [null as string | null],
    startYear: [null as number | null],
    endYear: [null as number | null],
    gradeOrGpa: [null as string | null],
  });

  protected readonly historyForm = this.formBuilder.nonNullable.group({
    employerName: ['', Validators.required],
    jobTitle: ['', Validators.required],
    startDate: ['', Validators.required],
    endDate: [null as string | null],
    isCurrent: [false],
    responsibilities: [null as string | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));

    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.candidateId = id;
      this.isEditMode.set(true);
      this.load();
    }
  }

  private load(): void {
    if (!this.candidateId) {
      return;
    }

    this.candidateService.getById(this.candidateId).subscribe((detail) => this.applyDetail(detail));
  }

  private applyDetail(detail: CandidateDetail): void {
    const c = detail.candidate;
    this.candidateNumber.set(c.candidateNumber);
    this.candidateName.set(c.fullName);
    this.isBlacklisted.set(c.isBlacklisted);
    this.education.set([...detail.education]);
    this.employmentHistory.set([...detail.employmentHistory]);
    this.documents.set([...detail.documents]);

    this.form.patchValue({
      firstName: c.firstName,
      lastName: c.lastName,
      middleName: c.middleName,
      gender: this.genders.find((g) => g.name === c.gender)?.value ?? null,
      email: c.email,
      phone: c.phone,
      dateOfBirth: c.dateOfBirth,
      nationality: c.nationality,
      nationalId: c.nationalId,
      passportNumber: c.passportNumber,
      currentEmployer: c.currentEmployer,
      currentJobTitle: c.currentJobTitle,
      currentSalary: c.currentSalary,
      expectedSalary: c.expectedSalary,
      noticePeriodDays: c.noticePeriodDays,
      availabilityDate: c.availabilityDate,
      specialty: c.specialty,
      skillsSummary: c.skillsSummary,
      licensesSummary: c.licensesSummary,
      certificationsSummary: c.certificationsSummary,
      notes: c.notes,
    });
  }

  protected cancel(): void {
    this.router.navigate(['/candidates']);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    if (this.isEditMode() && this.candidateId) {
      this.candidateService
        .update({
          id: this.candidateId,
          firstName: value.firstName,
          lastName: value.lastName,
          middleName: value.middleName,
          gender: value.gender,
          email: value.email,
          phone: value.phone,
          dateOfBirth: value.dateOfBirth,
          nationality: value.nationality,
          nationalId: value.nationalId,
          passportNumber: value.passportNumber,
          currentEmployer: value.currentEmployer,
          currentJobTitle: value.currentJobTitle,
          currentSalary: value.currentSalary,
          expectedSalary: value.expectedSalary,
          noticePeriodDays: value.noticePeriodDays,
          availabilityDate: value.availabilityDate,
          specialty: value.specialty,
          skillsSummary: value.skillsSummary,
          licensesSummary: value.licensesSummary,
          certificationsSummary: value.certificationsSummary,
          notes: value.notes,
        })
        .subscribe({
          next: () => {
            this.toastService.success('Candidate updated.');
            this.load();
            this.saving.set(false);
          },
          error: () => {
            this.toastService.error('Failed to save candidate.');
            this.saving.set(false);
          },
        });
      return;
    }

    this.candidateService
      .create(
        {
          firstName: value.firstName,
          lastName: value.lastName,
          middleName: value.middleName,
          gender: value.gender,
          email: value.email,
          phone: value.phone,
          dateOfBirth: value.dateOfBirth,
          nationality: value.nationality,
          nationalId: value.nationalId,
          passportNumber: value.passportNumber,
          currentEmployer: value.currentEmployer,
          currentJobTitle: value.currentJobTitle,
          currentSalary: value.currentSalary,
          expectedSalary: value.expectedSalary,
          noticePeriodDays: value.noticePeriodDays,
          availabilityDate: value.availabilityDate,
          specialty: value.specialty,
          skillsSummary: value.skillsSummary,
          licensesSummary: value.licensesSummary,
          certificationsSummary: value.certificationsSummary,
          notes: value.notes,
          recruitmentSource: value.recruitmentSource,
          referredByEmployeeId: value.referredByEmployeeId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success('Candidate created.');
          this.router.navigate(['/candidates', result.id]);
        },
        error: () => {
          this.toastService.error('Failed to save candidate.');
          this.saving.set(false);
        },
      });
  }

  protected blacklist(): void {
    if (!this.candidateId) {
      return;
    }

    this.actionLoading.set(true);

    this.candidateService.setBlacklisted(this.candidateId, true, this.blacklistReasonInput || null).subscribe({
      next: () => {
        this.toastService.success('Candidate blacklisted.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to update blacklist status.');
        this.actionLoading.set(false);
      },
    });
  }

  protected unblacklist(): void {
    if (!this.candidateId) {
      return;
    }

    this.actionLoading.set(true);

    this.candidateService.setBlacklisted(this.candidateId, false, null).subscribe({
      next: () => {
        this.toastService.success('Blacklist removed.');
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to update blacklist status.');
        this.actionLoading.set(false);
      },
    });
  }

  protected addEducation(): void {
    if (this.educationForm.invalid || !this.candidateId) {
      return;
    }

    const value = this.educationForm.getRawValue();
    this.addingEducation.set(true);

    this.candidateService.addEducation(this.candidateId, value, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Education added.');
        this.addingEducation.set(false);
        this.educationForm.reset();
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to add education.');
        this.addingEducation.set(false);
      },
    });
  }

  protected addHistory(): void {
    if (this.historyForm.invalid || !this.candidateId) {
      return;
    }

    const value = this.historyForm.getRawValue();
    this.addingHistory.set(true);

    this.candidateService.addEmploymentHistory(this.candidateId, value, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Employment history added.');
        this.addingHistory.set(false);
        this.historyForm.reset({ isCurrent: false });
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to add employment history.');
        this.addingHistory.set(false);
      },
    });
  }

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.selectedFile.set(input.files?.[0] ?? null);
  }

  protected uploadDocument(): void {
    const file = this.selectedFile();

    if (!file || !this.candidateId) {
      return;
    }

    this.uploading.set(true);

    this.candidateService.uploadDocument(this.candidateId, this.uploadDocumentType, file).subscribe({
      next: () => {
        this.toastService.success('Document uploaded.');
        this.uploading.set(false);
        this.selectedFile.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to upload document.');
        this.uploading.set(false);
      },
    });
  }

  protected download(doc: CandidateDocument): void {
    this.candidateService.downloadDocument(doc.id, doc.fileName);
  }

  protected extractFromCv(): void {
    if (!this.candidateId) {
      return;
    }

    this.extractingCv.set(true);

    this.candidateService.generateCvExtraction(this.candidateId).subscribe({
      next: (extraction) => {
        this.form.patchValue(extraction);
        this.extractingCv.set(false);
        this.toastService.success('AI extraction complete -- review and edit before saving.');
      },
      error: () => {
        this.toastService.error('Failed to extract skills from CV (make sure a CV document is uploaded).');
        this.extractingCv.set(false);
      },
    });
  }
}
