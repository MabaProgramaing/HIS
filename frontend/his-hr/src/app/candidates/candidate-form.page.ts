import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  DuplicateCandidate,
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
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-form">
        <h1>{{ isEditMode() ? candidateName() : ('candidates.form.newTitle' | translate) }}</h1>

        @if (isEditMode()) {
          <div class="contract-form__status-bar">
            <span>
              {{ candidateNumber() }} &middot; {{ 'common.status' | translate }}:
              <strong>{{ (isBlacklisted() ? 'candidates.status.blacklisted' : 'common.active') | translate }}</strong>
            </span>
            <div class="contract-form__status-actions">
              @if (isBlacklisted()) {
                <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="unblacklist()">
                  {{ 'candidates.form.removeBlacklist' | translate }}
                </gl-button>
              } @else {
                <gl-input
                  [label]="'candidates.form.blacklistReason' | translate"
                  [(ngModel)]="blacklistReasonInput"
                  [ngModelOptions]="{ standalone: true }"
                />
                <gl-button variant="danger" [loading]="actionLoading()" (pressed)="blacklist()">{{ 'candidates.form.blacklist' | translate }}</gl-button>
              }
            </div>
          </div>

          <section class="contract-form__card candidate-form__duplicates">
            <div class="contract-form__section-title">{{ 'candidates.duplicates.title' | translate }}</div>
            @if (duplicates().length === 0) {
              <p class="candidate-form__empty">{{ 'candidates.duplicates.empty' | translate }}</p>
            } @else {
              <div class="candidate-form__list">
                @for (candidate of duplicates(); track candidate.candidateId) {
                  <div class="candidate-form__list-item">
                    <span>{{ candidate.fullName }} ({{ candidate.candidateNumber }}) — {{ candidate.dateOfBirth }}</span>
                    <span>{{ 'candidates.duplicates.matchedOn' | translate }}: {{ candidate.matchedOn.join(', ') }}</span>
                  </div>
                }
              </div>
            }
          </section>
        }

        <form [formGroup]="form" (ngSubmit)="save()" class="contract-form__card">
          <div class="contract-form__section-title">{{ 'candidates.form.sectionPersonalInfo' | translate }}</div>

          <div class="contract-form__row">
            <gl-input [label]="'candidates.form.firstName' | translate" formControlName="firstName" [required]="true" />
            <gl-input [label]="'candidates.form.lastName' | translate" formControlName="lastName" [required]="true" />
          </div>
          <div class="contract-form__row">
            <gl-input [label]="'candidates.form.middleName' | translate" formControlName="middleName" />
            <label class="contract-form__field" for="candidate-gender">
              {{ 'candidates.form.gender' | translate }}
              <p-select
                inputId="candidate-gender"
                formControlName="gender"
                [options]="genders()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'candidates.form.genderUnspecified' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </div>
          <div class="contract-form__row">
            <gl-input [label]="'candidates.form.email' | translate" type="text" formControlName="email" [required]="true" />
            <gl-input [label]="'candidates.form.phone' | translate" formControlName="phone" />
          </div>
          <div class="contract-form__row">
            <gl-input
              [label]="'candidates.form.dateOfBirth' | translate"
              type="date"
              [placeholder]="'candidates.form.datePlaceholder' | translate"
              formControlName="dateOfBirth"
            />
            <gl-input [label]="'candidates.form.nationality' | translate" formControlName="nationality" />
          </div>
          <div class="contract-form__row">
            <gl-input [label]="'candidates.form.nationalId' | translate" formControlName="nationalId" />
            <gl-input [label]="'candidates.form.passportNumber' | translate" formControlName="passportNumber" />
          </div>

          <div class="contract-form__section-title">{{ 'candidates.form.sectionCurrentSituation' | translate }}</div>

          <div class="contract-form__row">
            <gl-input [label]="'candidates.form.currentEmployer' | translate" formControlName="currentEmployer" />
            <gl-input [label]="'candidates.form.currentJobTitle' | translate" formControlName="currentJobTitle" />
          </div>
          <div class="contract-form__row">
            <gl-input [label]="'candidates.form.currentSalary' | translate" type="number" formControlName="currentSalary" />
            <gl-input [label]="'candidates.form.expectedSalary' | translate" type="number" formControlName="expectedSalary" />
          </div>
          <div class="contract-form__row">
            <gl-input [label]="'candidates.form.noticePeriodDays' | translate" type="number" formControlName="noticePeriodDays" />
            <gl-input
              [label]="'candidates.form.availabilityDate' | translate"
              type="date"
              [placeholder]="'candidates.form.datePlaceholder' | translate"
              formControlName="availabilityDate"
            />
          </div>

          <div class="contract-form__section-title">{{ 'candidates.form.sectionProfile' | translate }}</div>

          <gl-input [label]="'candidates.form.specialty' | translate" formControlName="specialty" />
          <gl-input [label]="'candidates.form.skillsSummary' | translate" formControlName="skillsSummary" />
          <gl-input [label]="'candidates.form.licensesSummary' | translate" formControlName="licensesSummary" />
          <gl-input [label]="'candidates.form.certificationsSummary' | translate" formControlName="certificationsSummary" />
          <gl-input [label]="'candidates.form.notes' | translate" formControlName="notes" />

          @if (!isEditMode()) {
            <div class="contract-form__section-title">{{ 'candidates.form.sectionSource' | translate }}</div>
            <div class="contract-form__row">
              <label class="contract-form__field" for="candidate-source">
                {{ 'candidates.form.recruitmentSource' | translate }} <span class="contract-form__required" aria-hidden="true">*</span>
                <p-select
                  inputId="candidate-source"
                  formControlName="recruitmentSource"
                  [options]="sources()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              @if (form.controls.recruitmentSource.value === 2) {
                <label class="contract-form__field" for="candidate-referred-by">
                  {{ 'candidates.form.referredBy' | translate }} <span class="contract-form__required" aria-hidden="true">*</span>
                  <p-select
                    inputId="candidate-referred-by"
                    formControlName="referredByEmployeeId"
                    [options]="employees()"
                    optionLabel="fullName"
                    optionValue="id"
                    [placeholder]="'candidates.form.selectEmployeePlaceholder' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>
              }
            </div>
          }

          <div class="contract-form__actions">
            <gl-button variant="secondary" type="button" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
          </div>
        </form>

        @if (isEditMode()) {
          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'candidates.form.education.sectionTitle' | translate }}</div>

            @if (education().length === 0) {
              <p class="candidate-form__empty">{{ 'candidates.form.education.empty' | translate }}</p>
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
                <gl-input [label]="'candidates.form.education.institution' | translate" formControlName="institution" [required]="true" />
                <gl-input [label]="'candidates.form.education.degree' | translate" formControlName="degree" [required]="true" />
              </div>
              <div class="contract-form__row">
                <gl-input [label]="'candidates.form.education.fieldOfStudy' | translate" formControlName="fieldOfStudy" />
                <gl-input [label]="'candidates.form.education.gradeOrGpa' | translate" formControlName="gradeOrGpa" />
              </div>
              <div class="contract-form__row">
                <gl-input [label]="'candidates.form.education.startYear' | translate" type="number" formControlName="startYear" />
                <gl-input [label]="'candidates.form.education.endYear' | translate" type="number" formControlName="endYear" />
              </div>
              <gl-button type="button" variant="secondary" [loading]="addingEducation()" [disabled]="educationForm.invalid" (pressed)="addEducation()">
                {{ 'candidates.form.education.addButton' | translate }}
              </gl-button>
            </form>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'candidates.form.history.sectionTitle' | translate }}</div>

            @if (employmentHistory().length === 0) {
              <p class="candidate-form__empty">{{ 'candidates.form.history.empty' | translate }}</p>
            } @else {
              <div class="candidate-form__list">
                @for (h of employmentHistory(); track h.id) {
                  <div class="candidate-form__list-item">
                    <span>{{ h.jobTitle }} — {{ h.employerName }}</span>
                    <span>{{ h.startDate }} – {{ h.isCurrent ? ('candidates.form.history.present' | translate) : (h.endDate ?? '?') }}</span>
                  </div>
                }
              </div>
            }

            <form [formGroup]="historyForm" (ngSubmit)="addHistory()" class="candidate-form__inline-form">
              <div class="contract-form__row">
                <gl-input [label]="'candidates.form.history.employer' | translate" formControlName="employerName" [required]="true" />
                <gl-input [label]="'candidates.form.history.jobTitle' | translate" formControlName="jobTitle" [required]="true" />
              </div>
              <div class="contract-form__row">
                <gl-input
                  [label]="'candidates.form.history.startDate' | translate"
                  type="date"
                  [placeholder]="'candidates.form.datePlaceholder' | translate"
                  formControlName="startDate"
                  [required]="true"
                />
                <gl-input
                  [label]="'candidates.form.history.endDate' | translate"
                  type="date"
                  [placeholder]="'candidates.form.history.endDatePlaceholder' | translate"
                  formControlName="endDate"
                />
              </div>
              <label class="contract-form__field" for="candidate-history-current">
                <p-checkbox inputId="candidate-history-current" [binary]="true" formControlName="isCurrent" />
                {{ 'candidates.form.history.currentRole' | translate }}
              </label>
              <gl-input [label]="'candidates.form.history.responsibilities' | translate" formControlName="responsibilities" />
              <gl-button type="button" variant="secondary" [loading]="addingHistory()" [disabled]="historyForm.invalid" (pressed)="addHistory()">
                {{ 'candidates.form.history.addButton' | translate }}
              </gl-button>
            </form>
          </section>

          <section class="contract-form__card">
            <div class="contract-form__section-title">{{ 'candidates.form.documents.sectionTitle' | translate }}</div>

            @if (documents().length === 0) {
              <p class="candidate-form__empty">{{ 'candidates.form.documents.empty' | translate }}</p>
            } @else {
              <div class="candidate-form__list">
                @for (doc of documents(); track doc.id) {
                  <div class="candidate-form__list-item">
                    <span>{{ documentTypeKey(doc.documentType) | translate }} — {{ doc.fileName }}</span>
                    <gl-button type="button" variant="ghost" (pressed)="download(doc)">{{ 'candidates.form.documents.download' | translate }}</gl-button>
                  </div>
                }
              </div>

              <div class="contract-form__actions">
                <gl-button type="button" variant="secondary" [loading]="extractingCv()" (pressed)="extractFromCv()">
                  {{ 'candidates.form.documents.extractWithAi' | translate }}
                </gl-button>
              </div>
            }

            <div class="candidate-form__inline-form">
              <label class="contract-form__field" for="candidate-document-type">
                {{ 'candidates.form.documents.documentType' | translate }}
                <p-select
                  inputId="candidate-document-type"
                  [(ngModel)]="uploadDocumentType"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="documentTypes()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>
              <label class="contract-form__field">
                {{ 'candidates.form.documents.file' | translate }}
                <input type="file" class="candidate-form__file-input" (change)="onFileSelected($event)" />
              </label>
              <gl-button type="button" variant="secondary" [loading]="uploading()" [disabled]="!selectedFile()" (pressed)="uploadDocument()">
                {{ 'candidates.form.documents.upload' | translate }}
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
  private readonly translate = inject(TranslateService);

  protected readonly genders = computed(() => {
    this.translate.currentLang();
    return GENDERS.map((g) => ({ value: g.value, label: this.translate.instant(`candidates.genders.${g.name.toLowerCase()}`) }));
  });
  protected readonly sources = computed(() => {
    this.translate.currentLang();
    return RECRUITMENT_SOURCES.map((s) => ({ value: s.value, label: this.translate.instant(`candidates.sources.${s.translationKey}`) }));
  });
  protected readonly documentTypes = computed(() => {
    this.translate.currentLang();
    return CANDIDATE_DOCUMENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`candidates.documentTypes.${t.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly education = signal<CandidateEducation[]>([]);
  protected readonly employmentHistory = signal<CandidateEmploymentHistory[]>([]);
  protected readonly documents = signal<CandidateDocument[]>([]);
  protected readonly duplicates = signal<DuplicateCandidate[]>([]);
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
    this.candidateService.findDuplicates(this.candidateId).subscribe((duplicates) => this.duplicates.set(duplicates));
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
      gender: GENDERS.find((g) => g.name === c.gender)?.value ?? null,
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

  protected documentTypeKey(name: string): string {
    const match = CANDIDATE_DOCUMENT_TYPES.find((t) => t.name === name);
    return match ? `candidates.documentTypes.${match.translationKey}` : name;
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
            this.toastService.success(this.translate.instant('candidates.toast.updated'));
            this.load();
            this.saving.set(false);
          },
          error: () => {
            this.toastService.error(this.translate.instant('candidates.toast.saveFailed'));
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
          this.toastService.success(this.translate.instant('candidates.toast.created'));
          this.router.navigate(['/candidates', result.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('candidates.toast.saveFailed'));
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
        this.toastService.success(this.translate.instant('candidates.toast.blacklisted'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('candidates.toast.blacklistStatusFailed'));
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
        this.toastService.success(this.translate.instant('candidates.toast.blacklistRemoved'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('candidates.toast.blacklistStatusFailed'));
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
        this.toastService.success(this.translate.instant('candidates.toast.educationAdded'));
        this.addingEducation.set(false);
        this.educationForm.reset();
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('candidates.toast.addEducationFailed'));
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
        this.toastService.success(this.translate.instant('candidates.toast.historyAdded'));
        this.addingHistory.set(false);
        this.historyForm.reset({ isCurrent: false });
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('candidates.toast.addHistoryFailed'));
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
        this.toastService.success(this.translate.instant('candidates.toast.documentUploaded'));
        this.uploading.set(false);
        this.selectedFile.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('candidates.toast.uploadFailed'));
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
        this.toastService.success(this.translate.instant('candidates.toast.aiExtractionComplete'));
      },
      error: () => {
        this.toastService.error(this.translate.instant('candidates.toast.aiExtractionFailed'));
        this.extractingCv.set(false);
      },
    });
  }
}
