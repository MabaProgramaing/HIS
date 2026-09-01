import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { SelectModule } from 'primeng/select';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { EmrNavComponent } from '../shared/emr-nav.component';
import {
  BIOLOGICAL_SEX_OPTIONS,
  BiologicalSex,
  CreatePatientRequest,
  PatientSearchResult,
} from '../patients/patient.models';
import { PatientService } from '../patients/patient.service';
import { ENCOUNTER_TYPE_OPTIONS, EncounterType } from '../encounters/encounter.models';
import { EncounterService } from '../encounters/encounter.service';

/** A search hit with the display name the picker needs; the API returns the parts, not the whole. */
interface PatientOption extends PatientSearchResult {
  fullName: string;
}

/**
 * Screen: New visit. The one thing a front desk does all day, in one place.
 *
 * A visit starts with a patient, and the patient either exists or does not -- so the screen asks
 * that first and refuses to guess. Searching before registering is deliberate: registering first and
 * checking later is how a hospital ends up with the same person under three MRNs, and the
 * duplicate-merge screen exists because that keeps happening.
 *
 * The registration path asks only for what identifies a person. Everything else about them belongs
 * on the chart, and a queue at the front desk is the worst possible moment to collect it.
 */
@Component({
  selector: 'his-emr-new-visit-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    TranslatePipe,
    EmrNavComponent,
    ClinicalLookupComponent,
    ButtonComponent,
    InputComponent,
    AutoCompleteModule,
    SelectModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="new-visit">
        <header class="new-visit__header">
          <div>
            <h1>{{ 'emr.s.newVisit' | translate }}</h1>
            <p class="new-visit__subtitle">{{ 'emr.s.newVisitSubtitle' | translate }}</p>
          </div>
        </header>

        <ol class="new-visit__steps">
          <li class="new-visit__step" [class.new-visit__step--active]="!patientChosen()">
            <span class="new-visit__step-number">1</span>
            {{ 'emr.s.stepPatient' | translate }}
          </li>
          <li class="new-visit__step" [class.new-visit__step--active]="patientChosen()">
            <span class="new-visit__step-number">2</span>
            {{ 'emr.s.stepVisit' | translate }}
          </li>
        </ol>

        <section class="new-visit__panel">
          <h2>{{ 'emr.s.stepPatient' | translate }}</h2>

          @if (patientChosen()) {
            <div class="new-visit__chosen">
              <div>
                <span class="new-visit__chosen-name">{{ chosenLabel() }}</span>
                <span class="new-visit__meta">{{ chosenMeta() }}</span>
              </div>
              <gl-button variant="secondary" (pressed)="changePatient()">
                {{ 'emr.s.changePatient' | translate }}
              </gl-button>
            </div>
          } @else {
            <div class="new-visit__modes" role="group" [attr.aria-label]="'emr.s.stepPatient' | translate">
              <button
                type="button"
                class="new-visit__mode"
                [class.new-visit__mode--active]="mode() === 'existing'"
                [attr.aria-pressed]="mode() === 'existing'"
                (click)="mode.set('existing')"
              >
                {{ 'emr.s.existingPatient' | translate }}
              </button>
              <button
                type="button"
                class="new-visit__mode"
                [class.new-visit__mode--active]="mode() === 'new'"
                [attr.aria-pressed]="mode() === 'new'"
                (click)="mode.set('new')"
              >
                {{ 'emr.s.registerNewPatient' | translate }}
              </button>
            </div>

            @if (mode() === 'existing') {
              <label class="new-visit__field" for="new-visit-patient">
                {{ 'emr.s.searchPatient' | translate }}
                <p-autocomplete
                  inputId="new-visit-patient"
                  [ngModel]="null"
                  [ngModelOptions]="{ standalone: true }"
                  (ngModelChange)="onPatientPicked($event)"
                  [suggestions]="patientSuggestions()"
                  (completeMethod)="searchPatients($event)"
                  [forceSelection]="true"
                  [delay]="250"
                  [placeholder]="'emr.s.searchPatientPlaceholder' | translate"
                  optionLabel="fullName"
                  fluid
                >
                  <ng-template let-option #item>
                    <div class="new-visit__option">
                      <span>{{ option.fullName }}</span>
                      <span class="new-visit__meta">
                        MRN {{ option.mrn }} · {{ option.dateOfBirth }} · {{ option.biologicalSex }}
                      </span>
                    </div>
                  </ng-template>
                </p-autocomplete>
              </label>
              <p class="new-visit__hint">{{ 'emr.s.searchBeforeRegisterHint' | translate }}</p>
            } @else {
              <form [formGroup]="patientForm" class="new-visit__grid">
                <gl-input [label]="'emr.s.firstName' | translate" formControlName="firstName" [required]="true" />
                <gl-input [label]="'emr.s.lastName' | translate" formControlName="lastName" [required]="true" />
                <gl-input
                  [label]="'emr.s.dateOfBirth' | translate"
                  formControlName="dateOfBirth"
                  type="date"
                  [required]="true"
                />
                <label class="new-visit__field" for="new-visit-sex">
                  {{ 'emr.s.biologicalSex' | translate }}
                  <p-select
                    inputId="new-visit-sex"
                    formControlName="biologicalSex"
                    [options]="sexOptions"
                    appendTo="body"
                  />
                </label>
                <gl-input [label]="'emr.s.nationalId' | translate" formControlName="nationalId" />
                <gl-input [label]="'emr.s.phoneNumber' | translate" formControlName="phoneNumber" />
              </form>
              <p class="new-visit__hint">{{ 'emr.s.registerMinimalHint' | translate }}</p>
            }
          }
        </section>

        <section class="new-visit__panel" [class.new-visit__panel--muted]="!patientChosen()">
          <h2>{{ 'emr.s.stepVisit' | translate }}</h2>

          <form [formGroup]="visitForm" class="new-visit__grid">
            <label class="new-visit__field" for="new-visit-type">
              {{ 'emr.s.encounterType' | translate }}
              <p-select
                inputId="new-visit-type"
                formControlName="encounterType"
                [options]="encounterTypes"
                appendTo="body"
              />
            </label>

            <his-emr-clinical-lookup
              [source]="departmentSource"
              [label]="'emr.s.department' | translate"
              [item]="department()"
              (itemChange)="changeDepartment($event)"
            />

            <his-emr-clinical-lookup
              [source]="providerSource"
              [label]="'emr.s.attendingProvider' | translate"
              [item]="provider()"
              (itemChange)="provider.set($event)"
            />

            <his-emr-clinical-lookup
              [source]="facilitySource"
              [label]="'emr.s.facility' | translate"
              [required]="true"
              [item]="facility()"
              (itemChange)="facility.set($event)"
            />
            @if (reasonSource(); as source) {
              <his-emr-clinical-lookup
                [source]="source"
                [label]="'emr.s.reasonForVisit' | translate"
                [required]="true"
                [item]="reason()"
                (itemChange)="reason.set($event)"
              />
            } @else {
              <p class="new-visit__hint new-visit__hint--blocking">
                {{ 'emr.s.chooseDepartmentFirst' | translate }}
              </p>
            }
            <gl-input [label]="'emr.s.chiefComplaint' | translate" formControlName="chiefComplaint" />
            <gl-input [label]="'emr.s.location' | translate" formControlName="location" />
          </form>

          <p class="new-visit__hint">{{ 'emr.s.departmentHint' | translate }}</p>

          <div class="new-visit__actions">
            <gl-button [loading]="saving()" [disabled]="!canStart()" (pressed)="startVisit()">
              {{ 'emr.s.startVisit' | translate }}
            </gl-button>
          </div>
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './new-visit.page.scss',
})
export class NewVisitPage {
  private readonly patientService = inject(PatientService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);

  protected readonly mode = signal<'existing' | 'new'>('existing');
  protected readonly saving = signal(false);
  protected readonly patientSuggestions = signal<PatientOption[]>([]);
  protected readonly chosenPatient = signal<PatientOption | null>(null);
  protected readonly department = signal<ClinicalLookupItem | null>(null);
  protected readonly facility = signal<ClinicalLookupItem | null>(null);
  protected readonly provider = signal<ClinicalLookupItem | null>(null);

  protected readonly sexOptions = BIOLOGICAL_SEX_OPTIONS;
  protected readonly encounterTypes = ENCOUNTER_TYPE_OPTIONS;
  protected readonly departmentSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };
  protected readonly facilitySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'facility' };
  protected readonly providerSource: ClinicalLookupSource = { kind: 'users' };

  protected readonly patientForm = this.formBuilder.nonNullable.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    dateOfBirth: ['', Validators.required],
    biologicalSex: ['Unknown' as BiologicalSex, Validators.required],
    nationalId: [''],
    phoneNumber: [''],
  });

  protected readonly visitForm = this.formBuilder.nonNullable.group({
    encounterType: ['Outpatient' as EncounterType, Validators.required],
    chiefComplaint: [''],
    location: [''],
  });

  protected readonly reason = signal<ClinicalLookupItem | null>(null);

  /**
   * The reasons a visit can be for, narrowed to the department that will see the patient. There is
   * no useful list before the department is known -- "what are they here for" has ninety-six
   * answers across the hospital and five inside any one department.
   */
  protected readonly reasonSource = computed<ClinicalLookupSource | null>(() => {
    const departmentCode = this.department()?.code;

    return departmentCode
      ? { kind: 'catalog', catalog: 'visit-reason', parentCode: departmentCode }
      : null;
  });

  /** Step 2 opens once step 1 can produce a patient -- an existing one, or a valid new one. */
  protected readonly patientChosen = computed(() => this.chosenPatient() !== null);

  protected readonly chosenLabel = computed(() => this.chosenPatient()?.fullName ?? '');

  protected readonly chosenMeta = computed(() => {
    const patient = this.chosenPatient();
    return patient ? `MRN ${patient.mrn} · ${patient.dateOfBirth} · ${patient.biologicalSex}` : '';
  });

  /** A reason belongs to one department, so it cannot survive a change of department. */
  protected changeDepartment(department: ClinicalLookupItem | null): void {
    this.department.set(department);
    this.reason.set(null);
  }

  protected canStart(): boolean {
    if (this.visitForm.invalid || this.facility() === null || this.reason() === null) {
      return false;
    }

    return this.mode() === 'existing' ? this.patientChosen() : this.patientForm.valid;
  }

  protected searchPatients(event: AutoCompleteCompleteEvent): void {
    const term = event.query.trim();

    if (term.length < 2) {
      this.patientSuggestions.set([]);
      return;
    }

    this.patientService.search(term, null, 10).subscribe({
      next: (page) =>
        this.patientSuggestions.set(
          page.items.map((patient) => ({ ...patient, fullName: `${patient.firstName} ${patient.lastName}`.trim() })),
        ),
      error: () => this.patientSuggestions.set([]),
    });
  }

  protected onPatientPicked(value: PatientOption | string | null): void {
    // forceSelection still streams keystrokes through ngModel; only a real selection counts.
    this.chosenPatient.set(typeof value === 'string' ? null : value);
  }

  protected changePatient(): void {
    this.chosenPatient.set(null);
    this.patientSuggestions.set([]);
  }

  protected startVisit(): void {
    if (!this.canStart() || this.saving()) {
      return;
    }

    this.saving.set(true);

    const existing = this.chosenPatient();

    if (existing) {
      this.openEncounterFor(existing.id);
      return;
    }

    // Register, then open the visit against the patient that came back. The two are sequential
    // rather than parallel because the second genuinely needs the first's id.
    this.patientService.create(this.buildPatient()).subscribe({
      next: ({ id }) => this.openEncounterFor(id),
      error: (error: { message?: string }) => {
        this.saving.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.patientCreateFailed'));
      },
    });
  }

  private buildPatient(): CreatePatientRequest {
    const value = this.patientForm.getRawValue();

    return {
      firstName: value.firstName.trim(),
      lastName: value.lastName.trim(),
      middleName: null,
      dateOfBirth: value.dateOfBirth,
      biologicalSex: value.biologicalSex,
      gender: null,
      bloodType: 'Unknown',
      phoneNumber: value.phoneNumber.trim() || null,
      email: null,
      addressLine: null,
      city: null,
      nationalId: value.nationalId.trim() || null,
    };
  }

  private openEncounterFor(patientId: string): void {
    const value = this.visitForm.getRawValue();

    this.encounterService
      .open({
        patientId,
        encounterType: value.encounterType,
        // Derived from the chosen catalog entry rather than typed, so the wording is controlled
        // even while the encounter still stores the reason as text.
        reason: this.reason()?.nameEn ?? '',
        facility: this.facility()?.nameEn ?? '',
        facilityItemId: this.facility()?.id ?? null,
        chiefComplaint: value.chiefComplaint.trim() || null,
        department: null,
        departmentItemId: this.department()?.id ?? null,
        providerId: this.provider()?.id ?? null,
        location: value.location.trim() || null,
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.toastService.success(this.translate.instant('emr.s.visitStarted'));
          this.router.navigate(['/patients', patientId]);
        },
        error: (error: { message?: string }) => {
          this.saving.set(false);
          this.toastService.error(error?.message || this.translate.instant('emr.s.visitStartFailed'));
        },
      });
  }
}
