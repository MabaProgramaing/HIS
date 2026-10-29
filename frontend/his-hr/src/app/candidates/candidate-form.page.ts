import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
    DynamicFormComponent,
    FormsModule,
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
                <gl-input [multiline]="true"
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

        <form (ngSubmit)="save()" class="contract-form__card">
          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

          <div class="contract-form__actions">
            <gl-button variant="secondary" type="button" (pressed)="cancel()">{{ 'common.cancel' | translate }}</gl-button>
            <gl-button [loading]="saving()" [disabled]="!formState.valid()" (pressed)="save()">{{ 'common.save' | translate }}</gl-button>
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

            <form (ngSubmit)="addEducation()" class="candidate-form__inline-form">
              <pf-dynamic-form [definition]="educationFormDefinition()" [form]="educationForm" />
              <gl-button type="button" variant="secondary" [loading]="addingEducation()" [disabled]="!educationFormState.valid()" (pressed)="addEducation()">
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

            <form (ngSubmit)="addHistory()" class="candidate-form__inline-form">
              <pf-dynamic-form [definition]="historyFormDefinition()" [form]="historyForm" />
              <gl-button type="button" variant="secondary" [loading]="addingHistory()" [disabled]="!historyFormState.valid()" (pressed)="addHistory()">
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
  private readonly translate = inject(TranslateService);

  protected readonly genderFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return GENDERS.map((g) => ({ id: String(g.value), label: this.translate.instant(`candidates.genders.${g.name.toLowerCase()}`) }));
  });
  protected readonly sourceFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return RECRUITMENT_SOURCES.map((s) => ({ id: String(s.value), label: this.translate.instant(`candidates.sources.${s.translationKey}`) }));
  });
  protected readonly documentTypes = computed(() => {
    this.translate.currentLang();
    return CANDIDATE_DOCUMENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`candidates.documentTypes.${t.translationKey}`) }));
  });
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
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

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'firstName', fieldType: 'text', required: true },
    { key: 'lastName', fieldType: 'text', required: true },
    { key: 'middleName', fieldType: 'text' },
    { key: 'gender', fieldType: 'select' },
    { key: 'email', fieldType: 'text', required: true },
    { key: 'phone', fieldType: 'text' },
    { key: 'dateOfBirth', fieldType: 'date' },
    { key: 'nationality', fieldType: 'text' },
    { key: 'nationalId', fieldType: 'text' },
    { key: 'passportNumber', fieldType: 'text' },
    { key: 'currentEmployer', fieldType: 'text' },
    { key: 'currentJobTitle', fieldType: 'text' },
    { key: 'currentSalary', fieldType: 'number' },
    { key: 'expectedSalary', fieldType: 'number' },
    { key: 'noticePeriodDays', fieldType: 'number' },
    { key: 'availabilityDate', fieldType: 'date' },
    { key: 'specialty', fieldType: 'text' },
    { key: 'skillsSummary', fieldType: 'textarea' },
    { key: 'licensesSummary', fieldType: 'textarea' },
    { key: 'certificationsSummary', fieldType: 'textarea' },
    { key: 'notes', fieldType: 'textarea' },
    { key: 'recruitmentSource', fieldType: 'select', required: true },
    { key: 'referredByEmployeeId', fieldType: 'select' },
  ];

  protected readonly form = buildFormGroup({ id: 'candidate', fields: CandidateFormPage.FORM_FIELDS }, { recruitmentSource: '1' });
  protected readonly formState = trackFormInstanceState(this.form);
  protected readonly recruitmentSourceValue = signal<string | null>('1');

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const editMode = this.isEditMode();
    const isReferral = this.recruitmentSourceValue() === '2';

    const fieldsByKey: Record<string, FieldDefinition> = {
      firstName: { ...CandidateFormPage.FORM_FIELDS[0], label: this.translate.instant('candidates.form.firstName') },
      lastName: { ...CandidateFormPage.FORM_FIELDS[1], label: this.translate.instant('candidates.form.lastName') },
      middleName: { ...CandidateFormPage.FORM_FIELDS[2], label: this.translate.instant('candidates.form.middleName') },
      gender: { ...CandidateFormPage.FORM_FIELDS[3], label: this.translate.instant('candidates.form.gender'), props: { options: this.genderFieldOptions(), showClear: true, placeholder: this.translate.instant('candidates.form.genderUnspecified') } },
      email: { ...CandidateFormPage.FORM_FIELDS[4], label: this.translate.instant('candidates.form.email') },
      phone: { ...CandidateFormPage.FORM_FIELDS[5], label: this.translate.instant('candidates.form.phone') },
      dateOfBirth: { ...CandidateFormPage.FORM_FIELDS[6], label: this.translate.instant('candidates.form.dateOfBirth'), props: { placeholder: this.translate.instant('candidates.form.datePlaceholder') } },
      nationality: { ...CandidateFormPage.FORM_FIELDS[7], label: this.translate.instant('candidates.form.nationality') },
      nationalId: { ...CandidateFormPage.FORM_FIELDS[8], label: this.translate.instant('candidates.form.nationalId') },
      passportNumber: { ...CandidateFormPage.FORM_FIELDS[9], label: this.translate.instant('candidates.form.passportNumber') },
      currentEmployer: { ...CandidateFormPage.FORM_FIELDS[10], label: this.translate.instant('candidates.form.currentEmployer') },
      currentJobTitle: { ...CandidateFormPage.FORM_FIELDS[11], label: this.translate.instant('candidates.form.currentJobTitle') },
      currentSalary: { ...CandidateFormPage.FORM_FIELDS[12], label: this.translate.instant('candidates.form.currentSalary') },
      expectedSalary: { ...CandidateFormPage.FORM_FIELDS[13], label: this.translate.instant('candidates.form.expectedSalary') },
      noticePeriodDays: { ...CandidateFormPage.FORM_FIELDS[14], label: this.translate.instant('candidates.form.noticePeriodDays') },
      availabilityDate: { ...CandidateFormPage.FORM_FIELDS[15], label: this.translate.instant('candidates.form.availabilityDate'), props: { placeholder: this.translate.instant('candidates.form.datePlaceholder') } },
      specialty: { ...CandidateFormPage.FORM_FIELDS[16], label: this.translate.instant('candidates.form.specialty') },
      skillsSummary: { ...CandidateFormPage.FORM_FIELDS[17], label: this.translate.instant('candidates.form.skillsSummary') },
      licensesSummary: { ...CandidateFormPage.FORM_FIELDS[18], label: this.translate.instant('candidates.form.licensesSummary') },
      certificationsSummary: { ...CandidateFormPage.FORM_FIELDS[19], label: this.translate.instant('candidates.form.certificationsSummary') },
      notes: { ...CandidateFormPage.FORM_FIELDS[20], label: this.translate.instant('candidates.form.notes') },
      recruitmentSource: { ...CandidateFormPage.FORM_FIELDS[21], label: this.translate.instant('candidates.form.recruitmentSource'), props: { options: this.sourceFieldOptions() } },
      referredByEmployeeId: { ...CandidateFormPage.FORM_FIELDS[22], label: this.translate.instant('candidates.form.referredBy'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('candidates.form.selectEmployeePlaceholder') } },
    };

    const keys = [
      'firstName', 'lastName', 'middleName', 'gender', 'email', 'phone', 'dateOfBirth', 'nationality', 'nationalId', 'passportNumber',
      'currentEmployer', 'currentJobTitle', 'currentSalary', 'expectedSalary', 'noticePeriodDays', 'availabilityDate',
      'specialty', 'skillsSummary', 'licensesSummary', 'certificationsSummary', 'notes',
    ];

    if (!editMode) {
      keys.push('recruitmentSource');

      if (isReferral) {
        keys.push('referredByEmployeeId');
      }
    }

    return { id: 'candidate', fields: keys.map((key) => fieldsByKey[key]) };
  });

  private static readonly EDUCATION_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'institution', fieldType: 'text', required: true },
    { key: 'degree', fieldType: 'text', required: true },
    { key: 'fieldOfStudy', fieldType: 'text' },
    { key: 'gradeOrGpa', fieldType: 'text' },
    { key: 'startYear', fieldType: 'number' },
    { key: 'endYear', fieldType: 'number' },
  ];

  protected readonly educationForm = buildFormGroup({ id: 'candidate-education', fields: CandidateFormPage.EDUCATION_FORM_FIELDS }, {});
  protected readonly educationFormState = trackFormInstanceState(this.educationForm);

  protected readonly educationFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'candidate-education',
      fields: [
        { ...CandidateFormPage.EDUCATION_FORM_FIELDS[0], label: this.translate.instant('candidates.form.education.institution') },
        { ...CandidateFormPage.EDUCATION_FORM_FIELDS[1], label: this.translate.instant('candidates.form.education.degree') },
        { ...CandidateFormPage.EDUCATION_FORM_FIELDS[2], label: this.translate.instant('candidates.form.education.fieldOfStudy') },
        { ...CandidateFormPage.EDUCATION_FORM_FIELDS[3], label: this.translate.instant('candidates.form.education.gradeOrGpa') },
        { ...CandidateFormPage.EDUCATION_FORM_FIELDS[4], label: this.translate.instant('candidates.form.education.startYear') },
        { ...CandidateFormPage.EDUCATION_FORM_FIELDS[5], label: this.translate.instant('candidates.form.education.endYear') },
      ],
    };
  });

  private static readonly HISTORY_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'employerName', fieldType: 'text', required: true },
    { key: 'jobTitle', fieldType: 'text', required: true },
    { key: 'startDate', fieldType: 'date', required: true },
    { key: 'endDate', fieldType: 'date' },
    { key: 'isCurrent', fieldType: 'checkbox' },
    { key: 'responsibilities', fieldType: 'textarea' },
  ];

  protected readonly historyForm = buildFormGroup({ id: 'candidate-history', fields: CandidateFormPage.HISTORY_FORM_FIELDS }, { isCurrent: false });
  protected readonly historyFormState = trackFormInstanceState(this.historyForm);

  protected readonly historyFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'candidate-history',
      fields: [
        { ...CandidateFormPage.HISTORY_FORM_FIELDS[0], label: this.translate.instant('candidates.form.history.employer') },
        { ...CandidateFormPage.HISTORY_FORM_FIELDS[1], label: this.translate.instant('candidates.form.history.jobTitle') },
        { ...CandidateFormPage.HISTORY_FORM_FIELDS[2], label: this.translate.instant('candidates.form.history.startDate') },
        { ...CandidateFormPage.HISTORY_FORM_FIELDS[3], label: this.translate.instant('candidates.form.history.endDate'), props: { placeholder: this.translate.instant('candidates.form.history.endDatePlaceholder') } },
        { ...CandidateFormPage.HISTORY_FORM_FIELDS[4], label: this.translate.instant('candidates.form.history.currentRole') },
        { ...CandidateFormPage.HISTORY_FORM_FIELDS[5], label: this.translate.instant('candidates.form.history.responsibilities') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.form.controls['recruitmentSource'].valueChanges.subscribe((value) => this.recruitmentSourceValue.set(value));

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

    const genderValue = GENDERS.find((g) => g.name === c.gender)?.value;

    this.form.patchValue({
      firstName: c.firstName,
      lastName: c.lastName,
      middleName: c.middleName,
      gender: genderValue === undefined ? null : String(genderValue),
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
          gender: value.gender === null ? null : Number(value.gender),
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
          gender: value.gender === null ? null : Number(value.gender),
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
          recruitmentSource: Number(value.recruitmentSource),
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
