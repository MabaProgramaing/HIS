import { ChangeDetectionStrategy, Component, Input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { calculateAge, fullName, Patient } from '../patients/patient.models';

/**
 * Strong, always-visible patient-context banner — spec requires this to prevent accidental
 * documentation under the wrong patient (Master EMR Spec §7).
 */
@Component({
  selector: 'his-emr-patient-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    @if (patient) {
      <header class="patient-header">
        <div class="patient-header__identity">
          <h1>{{ fullName(patient) }}</h1>
          <span class="patient-header__mrn">MRN: {{ patient.mrn }}</span>
          @if (!patient.isActive) {
            <span class="patient-header__inactive-badge">Inactive</span>
          }
        </div>
        <dl class="patient-header__facts">
          <div><dt>DOB</dt><dd>{{ patient.dateOfBirth }} ({{ calculateAge(patient.dateOfBirth) }}y)</dd></div>
          <div><dt>Sex</dt><dd>{{ patient.biologicalSex }}</dd></div>
          <div><dt>Blood Type</dt><dd>{{ patient.bloodType }}</dd></div>
          <div><dt>Phone</dt><dd>{{ patient.phoneNumber || '—' }}</dd></div>
        </dl>
        <a class="patient-header__edit" [routerLink]="['/patients', patient.id, 'edit']">Edit demographics</a>
      </header>
    }
  `,
})
export class PatientHeaderComponent {
  @Input() patient: Patient | null = null;

  protected readonly fullName = fullName;
  protected readonly calculateAge = calculateAge;
}
