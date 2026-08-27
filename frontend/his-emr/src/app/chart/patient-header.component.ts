import { ChangeDetectionStrategy, Component, Input, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { calculateAge, fullName, Patient } from '../patients/patient.models';
import { PatientService } from '../patients/patient.service';

/**
 * Strong, always-visible patient-context banner — spec requires this to prevent accidental
 * documentation under the wrong patient (Master EMR Spec §7). Also surfaces the confidentiality
 * classification (spec §85) and a break-glass access action (spec §84) here, since this is the
 * one place every chart view already passes through.
 */
@Component({
  selector: 'his-emr-patient-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, ButtonComponent, InputComponent],
  template: `
    @if (patient) {
      <header class="patient-header">
        <div class="patient-header__identity">
          <h1>{{ fullName(patient) }}</h1>
          <span class="patient-header__mrn">MRN: {{ patient.mrn }}</span>
          @if (!patient.isActive) {
            <span class="patient-header__inactive-badge">Inactive</span>
          }
          @if (patient.confidentialityLevel !== 'Normal') {
            <span class="patient-header__confidentiality-badge">{{ patient.confidentialityLevel }}</span>
          }
        </div>
        <dl class="patient-header__facts">
          <div><dt>DOB</dt><dd>{{ patient.dateOfBirth }} ({{ calculateAge(patient.dateOfBirth) }}y)</dd></div>
          <div><dt>Sex</dt><dd>{{ patient.biologicalSex }}</dd></div>
          <div><dt>Blood Type</dt><dd>{{ patient.bloodType }}</dd></div>
          <div><dt>Phone</dt><dd>{{ patient.phoneNumber || '—' }}</dd></div>
        </dl>
        <a class="patient-header__edit" [routerLink]="['/patients', patient.id, 'edit']">Edit demographics</a>
        @if (patient.confidentialityLevel !== 'Normal' && !breakGlassOpen()) {
          <gl-button variant="secondary" (pressed)="breakGlassOpen.set(true)">Break-glass access</gl-button>
        }
      </header>

      @if (breakGlassOpen()) {
        <div class="patient-header__break-glass">
          <gl-input
            label="Reason for break-glass access (recorded on the audit trail)"
            [(ngModel)]="breakGlassReason"
            [required]="true"
          />
          <div class="patient-header__break-glass-actions">
            <gl-button variant="secondary" (pressed)="cancelBreakGlass()">Cancel</gl-button>
            <gl-button
              [disabled]="!breakGlassReason.trim()"
              [loading]="recordingBreakGlass()"
              (pressed)="recordBreakGlassAccess(patient.id)"
            >
              Record Access
            </gl-button>
          </div>
        </div>
      }
    }
  `,
})
export class PatientHeaderComponent {
  @Input() patient: Patient | null = null;

  private readonly patientService = inject(PatientService);
  private readonly toastService = inject(ToastService);

  protected readonly fullName = fullName;
  protected readonly calculateAge = calculateAge;
  protected readonly recordingBreakGlass = signal(false);
  protected readonly breakGlassOpen = signal(false);

  protected breakGlassReason = '';

  protected cancelBreakGlass(): void {
    this.breakGlassOpen.set(false);
    this.breakGlassReason = '';
  }

  protected recordBreakGlassAccess(patientId: string): void {
    const reason = this.breakGlassReason.trim();

    if (!reason) {
      return;
    }

    this.recordingBreakGlass.set(true);

    this.patientService.recordBreakGlassAccess(patientId, reason).subscribe({
      next: () => {
        this.toastService.success('Break-glass access recorded.');
        this.recordingBreakGlass.set(false);
        this.cancelBreakGlass();
      },
      error: () => {
        this.toastService.error('Failed to record break-glass access.');
        this.recordingBreakGlass.set(false);
      },
    });
  }
}
