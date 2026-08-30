import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiClient, AppShellLayoutComponent, ButtonComponent, ConfirmDialogService, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { BIOLOGICAL_SEX_OPTIONS, BLOOD_TYPE_OPTIONS, BiologicalSex, BloodType, PATIENT_CONFIDENTIALITY_LEVEL_OPTIONS, PatientConfidentialityLevel } from './patient.models';
import { PatientService } from './patient.service';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { DuplicateCandidate } from './patient.models';

@Component({
  selector: 'his-emr-patient-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, InputTextModule, AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, EmrNavComponent, SelectModule, ClinicalLookupComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="patient-form">
        <h1>{{ isEditMode() ? ('emr.s.editPatientDemographics' | translate) : ('emr.s.newPatient' | translate) }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()">
          <gl-input [label]="'emr.s.firstName' | translate" formControlName="firstName" />
          <gl-input [label]="'emr.s.middleName' | translate" formControlName="middleName" />
          <gl-input [label]="'emr.s.lastName' | translate" formControlName="lastName" />

          @if (!isEditMode()) {
            <label class="patient-form__field">
              {{ 'emr.s.dateOfBirth' | translate }}
              <input pInputText type="date" formControlName="dateOfBirth" />
            </label>
          }

          <label class="patient-form__field" for="patient-form-biological-sex">
            {{ 'emr.s.biologicalSex' | translate }}
            <p-select inputId="patient-form-biological-sex" formControlName="biologicalSex" [options]="biologicalSexOptions" />
          </label>

          <gl-input [label]="'emr.s.gender' | translate" formControlName="gender" />

          <label class="patient-form__field" for="patient-form-blood-type">
            {{ 'emr.s.bloodType' | translate }}
            <p-select inputId="patient-form-blood-type" formControlName="bloodType" [options]="bloodTypeOptions" />
          </label>

          @if (isEditMode()) {
            <label class="patient-form__field" for="patient-form-confidentiality">
              {{ 'emr.s.confidentialityLevel' | translate }}
              <p-select
                inputId="patient-form-confidentiality"
                [ngModel]="confidentialityLevel()"
                (ngModelChange)="confidentialityLevel.set($event)"
                [ngModelOptions]="{ standalone: true }"
                [options]="confidentialityOptions"
              />
            </label>
          }

          <gl-input [label]="'emr.s.phoneNumber' | translate" formControlName="phoneNumber" />
          <gl-input [label]="'emr.s.email' | translate" formControlName="email" />
          <gl-input [label]="'emr.s.address' | translate" formControlName="addressLine" />
          <gl-input [label]="'emr.s.city' | translate" formControlName="city" />
          <gl-input [label]="'emr.s.nationalId' | translate" formControlName="nationalId" />

          <div class="patient-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">{{ 'emr.s.cancel' | translate }}</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">{{ 'emr.s.save' | translate }}</gl-button>
          </div>
        </form>

        @if (isEditMode()) {
          <form [formGroup]="extendedForm" (ngSubmit)="saveExtended()" class="patient-form__extended">
            <h2>Extended Identification &amp; Demographics</h2>

            <gl-input [label]="'emr.s.arabicNameFull' | translate" formControlName="arabicName" />
            <gl-input [label]="'emr.s.passportNumber' | translate" formControlName="passportNumber" />
            <gl-input label="External Identifiers (system:value; ...)" formControlName="externalIdentifiers" />

            <his-emr-clinical-lookup [source]="maritalStatusSource" [label]="'emr.s.maritalStatus' | translate"
              [item]="maritalStatusItem()" (itemChange)="maritalStatusItem.set($event)" />
            <his-emr-clinical-lookup [source]="nationalitySource" [label]="'emr.s.nationality' | translate"
              [item]="nationalityItem()" (itemChange)="nationalityItem.set($event)" />
            <his-emr-clinical-lookup [source]="languageSource" [label]="'emr.s.preferredLanguage' | translate"
              [item]="languageItem()" (itemChange)="languageItem.set($event)" />
            <his-emr-clinical-lookup [source]="occupationSource" [label]="'emr.s.occupation' | translate"
              [item]="occupationItem()" (itemChange)="occupationItem.set($event)" />
            <his-emr-clinical-lookup [source]="citySource" [label]="'emr.s.cityCatalog' | translate"
              [item]="cityItem()" (itemChange)="cityItem.set($event)" />

            <gl-input [label]="'emr.s.secondaryPhone' | translate" formControlName="secondaryPhoneNumber" />
            <gl-input [label]="'emr.s.country' | translate" formControlName="country" />

            <h3>{{ 'emr.s.emergencyContact' | translate }}</h3>
            <gl-input [label]="'emr.s.name' | translate" formControlName="emergencyContactName" />
            <his-emr-clinical-lookup [source]="relationshipSource" [label]="'emr.s.relationship' | translate"
              [item]="emergencyRelationItem()" (itemChange)="emergencyRelationItem.set($event)" />
            <gl-input [label]="'emr.s.phone' | translate" formControlName="emergencyContactPhone" />

            <h3>{{ 'emr.s.guardianMinorsDependents' | translate }}</h3>
            <gl-input [label]="'emr.s.name' | translate" formControlName="guardianName" />
            <his-emr-clinical-lookup [source]="relationshipSource" [label]="'emr.s.relationship' | translate"
              [item]="guardianRelationItem()" (itemChange)="guardianRelationItem.set($event)" />
            <gl-input [label]="'emr.s.phone' | translate" formControlName="guardianPhone" />
            <gl-input [label]="'emr.s.authorizationInfo' | translate" formControlName="guardianAuthorizationInfo" />

            <div class="patient-form__actions">
              <gl-button [loading]="savingExtended()" (pressed)="saveExtended()">{{ 'emr.s.saveExtendedDemographics' | translate }}</gl-button>
            </div>
          </form>

          <section class="patient-form__status">
            <h2>{{ 'emr.s.patientStatus' | translate }}</h2>
            <div class="patient-form__actions">
              <gl-button variant="secondary" (pressed)="toggleVip()">{{ isVip() ? ('emr.s.removeVipFlag' | translate) : ('emr.s.markAsVip' | translate) }}</gl-button>
              @if (!isDeceased()) {
                <gl-button variant="danger" (pressed)="markDeceased()">{{ 'emr.s.markDeceased' | translate }}</gl-button>
              } @else {
                <p>Deceased{{ deceasedAt() ? ' — ' + deceasedAt()!.slice(0, 10) : '' }}</p>
              }
            </div>
          </section>

          <section class="patient-form__duplicates">
            <h2>{{ 'emr.s.possibleDuplicates' | translate }}</h2>
            @if (duplicates().length === 0) {
              <p>No duplicate candidates detected.</p>
            } @else {
              <ul>
                @for (candidate of duplicates(); track candidate.patientId) {
                  <li>
                    {{ candidate.fullName }} ({{ candidate.mrn }}) — DOB {{ candidate.dateOfBirth }} ·
                    score {{ candidate.score }} · matched on {{ candidate.matchedOn.join(', ') }}
                    @if (canRequestMerge()) {
                      <gl-button variant="secondary" (pressed)="requestMerge(candidate)">{{ 'emr.s.requestMergeIntoThisRecord' | translate }}</gl-button>
                    }
                  </li>
                }
                <p class="patient-form__merge-note">
                  {{ 'emr.s.aMergeMovesThisChartSRecordsIntoTheSelectedO' | translate }}
                </p>
              </ul>
            }
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class PatientFormPage {
  private readonly patientService = inject(PatientService);
  private readonly toastService = inject(ToastService);
  private readonly apiClient = inject(ApiClient);
  private readonly permissionService = inject(PermissionService);
  private readonly confirmDialogService = inject(ConfirmDialogService);

  protected readonly canRequestMerge = computed(() =>
    this.permissionService.hasPermission('emr:patient-merge:request'),
  );

  /** This chart is the duplicate being absorbed; the candidate survives. */
  protected requestMerge(candidate: DuplicateCandidate): void {
    const sourceId = this.patientId;

    if (!sourceId) {
      return;
    }

    this.confirmDialogService
      .confirm({
        title: 'Request a merge?',
        message: `This chart would be absorbed into ${candidate.fullName} (${candidate.mrn}). Nothing moves until a second person approves and the merge is explicitly executed.`,
        confirmLabel: 'Request merge',
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.apiClient
          .post<{ id: string }>('/emr/patient-merges', {
            sourcePatientId: sourceId,
            targetPatientId: candidate.patientId,
            reason: `Duplicate detection score ${candidate.score}, matched on ${candidate.matchedOn.join(', ')}.`,
          }, crypto.randomUUID())
          .subscribe({
            next: () => this.toastService.success('Merge requested — it now awaits review by a second person.'),
            error: () => this.toastService.error('Failed to request the merge. It may already be requested.'),
          });
      });
  }

  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly saving = signal(false);
  protected readonly savingExtended = signal(false);
  protected readonly isEditMode = signal(false);
  protected readonly duplicates = signal<DuplicateCandidate[]>([]);
  protected readonly isVip = signal(false);
  protected readonly isDeceased = signal(false);
  protected readonly deceasedAt = signal<string | null>(null);

  protected readonly maritalStatusSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'marital-status' };
  protected readonly nationalitySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'nationality' };
  protected readonly languageSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'language' };
  protected readonly occupationSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'occupation' };
  protected readonly citySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'city' };
  protected readonly relationshipSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'relationship' };
  protected readonly maritalStatusItem = signal<ClinicalLookupItem | null>(null);
  protected readonly nationalityItem = signal<ClinicalLookupItem | null>(null);
  protected readonly languageItem = signal<ClinicalLookupItem | null>(null);
  protected readonly occupationItem = signal<ClinicalLookupItem | null>(null);
  protected readonly cityItem = signal<ClinicalLookupItem | null>(null);
  protected readonly emergencyRelationItem = signal<ClinicalLookupItem | null>(null);
  protected readonly guardianRelationItem = signal<ClinicalLookupItem | null>(null);

  protected readonly biologicalSexOptions = BIOLOGICAL_SEX_OPTIONS;
  protected readonly bloodTypeOptions = BLOOD_TYPE_OPTIONS;
  protected readonly confidentialityOptions = PATIENT_CONFIDENTIALITY_LEVEL_OPTIONS;
  protected readonly confidentialityLevel = signal<PatientConfidentialityLevel>('Normal');
  private originalConfidentialityLevel: PatientConfidentialityLevel = 'Normal';

  private patientId: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    firstName: ['', Validators.required],
    middleName: [''],
    lastName: ['', Validators.required],
    dateOfBirth: ['', Validators.required],
    biologicalSex: ['Unknown' as BiologicalSex, Validators.required],
    gender: [''],
    bloodType: ['Unknown' as BloodType, Validators.required],
    phoneNumber: [''],
    email: [''],
    addressLine: [''],
    city: [''],
    nationalId: [''],
  });

  protected readonly extendedForm = this.formBuilder.nonNullable.group({
    arabicName: [''],
    passportNumber: [''],
    externalIdentifiers: [''],
    secondaryPhoneNumber: [''],
    country: [''],
    emergencyContactName: [''],
    emergencyContactPhone: [''],
    guardianName: [''],
    guardianPhone: [''],
    guardianAuthorizationInfo: [''],
  });

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.patientId = id;
      this.isEditMode.set(true);
      this.form.controls.dateOfBirth.disable();

      this.patientService.getById(id).subscribe((patient) => {
        this.form.patchValue({
          firstName: patient.firstName,
          middleName: patient.middleName ?? '',
          lastName: patient.lastName,
          dateOfBirth: patient.dateOfBirth,
          biologicalSex: patient.biologicalSex,
          gender: patient.gender ?? '',
          bloodType: patient.bloodType,
          phoneNumber: patient.phoneNumber ?? '',
          email: patient.email ?? '',
          addressLine: patient.addressLine ?? '',
          city: patient.city ?? '',
          nationalId: patient.nationalId ?? '',
        });
        this.confidentialityLevel.set(patient.confidentialityLevel);
        this.originalConfidentialityLevel = patient.confidentialityLevel;

        this.extendedForm.patchValue({
          arabicName: patient.arabicName ?? '',
          passportNumber: patient.passportNumber ?? '',
          externalIdentifiers: patient.externalIdentifiers ?? '',
          secondaryPhoneNumber: patient.secondaryPhoneNumber ?? '',
          country: patient.country ?? '',
          emergencyContactName: patient.emergencyContactName ?? '',
          emergencyContactPhone: patient.emergencyContactPhone ?? '',
          guardianName: patient.guardianName ?? '',
          guardianPhone: patient.guardianPhone ?? '',
          guardianAuthorizationInfo: patient.guardianAuthorizationInfo ?? '',
        });
        this.isVip.set(patient.isVip);
        this.isDeceased.set(patient.isDeceased);
        this.deceasedAt.set(patient.deceasedAt);
        this.presetLookup(this.maritalStatusItem, patient.maritalStatusItemId, patient.maritalStatus);
        this.presetLookup(this.nationalityItem, patient.nationalityItemId, patient.nationality);
        this.presetLookup(this.languageItem, patient.preferredLanguageItemId, patient.preferredLanguage);
        this.presetLookup(this.occupationItem, patient.occupationItemId, patient.occupation);
        this.presetLookup(this.cityItem, patient.cityItemId, patient.city);
        this.presetLookup(this.emergencyRelationItem, patient.emergencyContactRelationItemId, patient.emergencyContactRelation);
        this.presetLookup(this.guardianRelationItem, patient.guardianRelationItemId, patient.guardianRelation);
      });

      this.patientService.findDuplicateCandidates(id).subscribe((candidates) => this.duplicates.set(candidates));
    }
  }

  /** Shows an already-stored coded value in its lookup without re-querying the server. */
  private presetLookup(
    target: { set(value: ClinicalLookupItem | null): void }, itemId: string | null, name: string | null): void {
    target.set(itemId ? { id: itemId, code: '', nameEn: name ?? '', nameAr: null, detail: null } : null);
  }

  protected saveExtended(): void {
    if (!this.patientId) {
      return;
    }

    const value = this.extendedForm.getRawValue();
    this.savingExtended.set(true);

    this.patientService
      .updateExtendedDemographics({
        patientId: this.patientId,
        passportNumber: value.passportNumber || null,
        externalIdentifiers: value.externalIdentifiers || null,
        arabicName: value.arabicName || null,
        maritalStatusItemId: this.maritalStatusItem()?.id ?? null,
        nationalityItemId: this.nationalityItem()?.id ?? null,
        preferredLanguageItemId: this.languageItem()?.id ?? null,
        occupationItemId: this.occupationItem()?.id ?? null,
        cityItemId: this.cityItem()?.id ?? null,
        secondaryPhoneNumber: value.secondaryPhoneNumber || null,
        country: value.country || null,
        emergencyContactName: value.emergencyContactName || null,
        emergencyContactRelationItemId: this.emergencyRelationItem()?.id ?? null,
        emergencyContactRelation: null,
        emergencyContactPhone: value.emergencyContactPhone || null,
        guardianName: value.guardianName || null,
        guardianRelationItemId: this.guardianRelationItem()?.id ?? null,
        guardianRelation: null,
        guardianPhone: value.guardianPhone || null,
        guardianAuthorizationInfo: value.guardianAuthorizationInfo || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Extended demographics saved.');
          this.savingExtended.set(false);
        },
        error: () => {
          this.toastService.error('Failed to save extended demographics.');
          this.savingExtended.set(false);
        },
      });
  }

  protected toggleVip(): void {
    if (!this.patientId) {
      return;
    }

    const next = !this.isVip();

    this.patientService.setVip(this.patientId, next).subscribe({
      next: () => {
        this.isVip.set(next);
        this.toastService.success(next ? 'Patient marked as VIP.' : 'VIP flag removed.');
      },
      error: () => this.toastService.error('Failed to update the VIP flag.'),
    });
  }

  protected markDeceased(): void {
    if (!this.patientId) {
      return;
    }

    this.patientService.markDeceased(this.patientId, new Date().toISOString()).subscribe({
      next: () => {
        this.isDeceased.set(true);
        this.deceasedAt.set(new Date().toISOString());
        this.toastService.success('Patient marked deceased.');
      },
      error: () => this.toastService.error('Failed to mark the patient deceased.'),
    });
  }

  protected cancel(): void {
    this.router.navigate(this.patientId ? ['/patients', this.patientId] : ['/patients']);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);

    const request$: Observable<unknown> = this.isEditMode()
      ? this.patientService.updateDemographics({
          id: this.patientId as string,
          firstName: value.firstName,
          middleName: value.middleName || null,
          lastName: value.lastName,
          biologicalSex: value.biologicalSex,
          gender: value.gender || null,
          bloodType: value.bloodType,
          phoneNumber: value.phoneNumber || null,
          email: value.email || null,
          addressLine: value.addressLine || null,
          city: value.city || null,
          nationalId: value.nationalId || null,
        })
      : this.patientService.create({
          firstName: value.firstName,
          middleName: value.middleName || null,
          lastName: value.lastName,
          dateOfBirth: value.dateOfBirth,
          biologicalSex: value.biologicalSex,
          gender: value.gender || null,
          bloodType: value.bloodType,
          phoneNumber: value.phoneNumber || null,
          email: value.email || null,
          addressLine: value.addressLine || null,
          city: value.city || null,
          nationalId: value.nationalId || null,
        });

    if (this.isEditMode() && this.confidentialityLevel() !== this.originalConfidentialityLevel) {
      this.patientService.classifyConfidentiality(this.patientId as string, this.confidentialityLevel()).subscribe({
        next: () => this.toastService.success('Confidentiality level updated.'),
        error: () => this.toastService.error('Failed to update the confidentiality level.'),
      });
    }

    request$.subscribe({
      next: (result) => {
        this.toastService.success(this.isEditMode() ? 'Patient demographics updated.' : 'Patient created.');
        const targetId = this.isEditMode() ? this.patientId : (result as { id: string }).id;
        this.router.navigate(['/patients', targetId]);
      },
      error: () => {
        this.toastService.error('Failed to save patient.');
        this.saving.set(false);
      },
    });
  }
}
