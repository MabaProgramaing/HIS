import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { BIOLOGICAL_SEX_OPTIONS, BLOOD_TYPE_OPTIONS, BiologicalSex, BloodType, PATIENT_CONFIDENTIALITY_LEVEL_OPTIONS, PatientConfidentialityLevel } from './patient.models';
import { PatientService } from './patient.service';
import { EmrNavComponent } from '../shared/emr-nav.component';

@Component({
  selector: 'his-emr-patient-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, EmrNavComponent, SelectModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="patient-form">
        <h1>{{ isEditMode() ? 'Edit Patient Demographics' : 'New Patient' }}</h1>

        <form [formGroup]="form" (ngSubmit)="save()">
          <gl-input label="First Name" formControlName="firstName" />
          <gl-input label="Middle Name" formControlName="middleName" />
          <gl-input label="Last Name" formControlName="lastName" />

          @if (!isEditMode()) {
            <label class="patient-form__field">
              Date of Birth
              <input pInputText type="date" formControlName="dateOfBirth" />
            </label>
          }

          <label class="patient-form__field" for="patient-form-biological-sex">
            Biological Sex
            <p-select inputId="patient-form-biological-sex" formControlName="biologicalSex" [options]="biologicalSexOptions" />
          </label>

          <gl-input label="Gender" formControlName="gender" />

          <label class="patient-form__field" for="patient-form-blood-type">
            Blood Type
            <p-select inputId="patient-form-blood-type" formControlName="bloodType" [options]="bloodTypeOptions" />
          </label>

          @if (isEditMode()) {
            <label class="patient-form__field" for="patient-form-confidentiality">
              Confidentiality Level
              <p-select
                inputId="patient-form-confidentiality"
                [ngModel]="confidentialityLevel()"
                (ngModelChange)="confidentialityLevel.set($event)"
                [ngModelOptions]="{ standalone: true }"
                [options]="confidentialityOptions"
              />
            </label>
          }

          <gl-input label="Phone Number" formControlName="phoneNumber" />
          <gl-input label="Email" formControlName="email" />
          <gl-input label="Address" formControlName="addressLine" />
          <gl-input label="City" formControlName="city" />
          <gl-input label="National ID" formControlName="nationalId" />

          <div class="patient-form__actions">
            <gl-button variant="secondary" (pressed)="cancel()">Cancel</gl-button>
            <gl-button [loading]="saving()" [disabled]="form.invalid" (pressed)="save()">Save</gl-button>
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
})
export class PatientFormPage {
  private readonly patientService = inject(PatientService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly saving = signal(false);
  protected readonly isEditMode = signal(false);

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
      });
    }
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
