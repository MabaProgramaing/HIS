import { TranslatePipe } from '@ngx-translate/core';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  ButtonComponent,
  InputComponent,
  ToastService,
} from '@greenland/his-shared';
import { calculateAge, fullName, Patient } from '../patients/patient.models';
import { PatientService } from '../patients/patient.service';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { severityTone } from '../shared/clinical-status';
import {
  lengthOfStayDays,
  PatientChartContext,
} from './patient-chart-context.models';

/**
 * The patient banner: pinned to the top of every chart screen so the clinician can never document
 * against the wrong patient, and never loses sight of where the patient is or what they react to
 * (Master EMR Spec §7, §85). Identity on the first row, live clinical context on the second --
 * encounter, bed location, attending, allergies and outstanding safety follow-ups.
 *
 * Isolation precautions and triage acuity are read from the patient's most recent triage
 * assessment, which is where the domain records them.
 */
@Component({
  selector: 'his-emr-patient-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    TranslatePipe,
    RouterLink,
    FormsModule,
    ButtonComponent,
    InputComponent,
    StatusBadgeComponent,
  ],
  template: `
    @if (patient(); as p) {
      <header
        class="patient-banner"
        [class.patient-banner--deceased]="p.isDeceased"
      >
        <div class="patient-banner__person">
          <span class="patient-banner__avatar" aria-hidden="true">{{
            initials(p)
          }}</span>
          <div class="patient-banner__identity">
            <div class="patient-banner__name-row">
              <h1 class="patient-banner__name">{{ fullName(p) }}</h1>
              @if (p.arabicName) {
                <span class="patient-banner__name-ar gl-rtl-field">{{
                  p.arabicName
                }}</span>
              }
            </div>
            <div class="patient-banner__ids">
              <span class="patient-banner__mrn">MRN {{ p.mrn }}</span>
              <span>{{ calculateAge(p.dateOfBirth) }}y</span>
              <span>{{ p.biologicalSex }}</span>
              <span>DOB {{ p.dateOfBirth }}</span>
              @if (p.bloodType !== 'Unknown') {
                <span class="patient-banner__blood">{{
                  bloodTypeLabel(p.bloodType)
                }}</span>
              }
            </div>
            <div class="patient-banner__flags">
              @if (p.isDeceased) {
                <his-emr-status-badge value="Deceased" />
              }
              @if (!p.isActive) {
                <his-emr-status-badge value="Inactive" />
              }
              @if (p.isVip) {
                <span class="gl-status gl-status--warning"
                  ><span class="gl-status__glyph" aria-hidden="true">★</span
                  >VIP</span
                >
              }
              @if (p.confidentialityLevel !== 'Normal') {
                <span class="gl-status gl-status--danger">
                  <span class="gl-status__glyph" aria-hidden="true">⚿</span
                  >{{ p.confidentialityLevel }}
                </span>
              }
            </div>
          </div>
        </div>

        <div class="patient-banner__context">
          @if (loadingContext()) {
            <span class="patient-banner__loading"
              >Loading clinical context…</span
            >
          } @else if (context(); as ctx) {
            @if (ctx.currentAdmission; as admission) {
              <button
                type="button"
                class="patient-banner__chip patient-banner__chip--admitted"
                (click)="openTab.emit('admissions')"
              >
                <span class="patient-banner__chip-label"
                  >Admitted · {{ admission.wardName }}</span
                >
                <span class="patient-banner__chip-value">
                  Room {{ admission.roomCode }} · Bed {{ admission.bedCode }} ·
                  day {{ lengthOfStayDays(admission.admittedAt) + 1 }}
                </span>
                @if (admission.responsibleProviderName) {
                  <span class="patient-banner__chip-meta"
                    >Attending: {{ admission.responsibleProviderName }}</span
                  >
                }
              </button>
            } @else {
              <span class="patient-banner__chip patient-banner__chip--muted">
                <span class="patient-banner__chip-label">{{
                  'emr.s.notAdmitted' | translate
                }}</span>
                <span class="patient-banner__chip-value">{{
                  'emr.s.outpatient' | translate
                }}</span>
              </span>
            }

            @if (ctx.currentEncounter; as encounter) {
              <button
                type="button"
                class="patient-banner__chip patient-banner__chip--encounter"
                (click)="openTab.emit('encounters')"
              >
                <span class="patient-banner__chip-label">
                  {{ encounter.encounterType }} encounter
                  <his-emr-status-badge [value]="encounter.status" />
                </span>
                <span class="patient-banner__chip-value">{{
                  encounter.reason
                }}</span>
                <span class="patient-banner__chip-meta">
                  {{ encounter.department || encounter.facility }}
                  @if (encounter.providerName) {
                    · {{ encounter.providerName }}
                  }
                </span>
              </button>
            } @else {
              <span class="patient-banner__chip patient-banner__chip--muted">
                <span class="patient-banner__chip-label">{{
                  'emr.s.noOpenEncounter2' | translate
                }}</span>
                <span class="patient-banner__chip-value">{{
                  'emr.s.historicalChartView' | translate
                }}</span>
              </span>
            }

            <button
              type="button"
              class="patient-banner__chip"
              [class]="allergyChipClass()"
              (click)="openTab.emit('allergies')"
            >
              <span class="patient-banner__chip-label">
                @if (ctx.activeAllergies.length === 0) {
                  {{ 'emr.s.noKnownAllergies' | translate }}
                } @else {
                  {{ 'emr.s.allergies' | translate }} ({{
                    ctx.activeAllergies.length
                  }})
                }
              </span>
              @if (ctx.activeAllergies.length > 0) {
                <span class="patient-banner__chip-value">{{
                  allergenSummary()
                }}</span>
                <span class="patient-banner__chip-meta">{{
                  worstAllergySeverity()
                }}</span>
              } @else {
                <span class="patient-banner__chip-value">{{
                  'emr.s.noAllergyRecordedOnThisChart' | translate
                }}</span>
              }
            </button>

            @if (ctx.activeAlertCount > 0) {
              <button
                type="button"
                class="patient-banner__chip"
                [class.patient-banner__chip--critical]="
                  ctx.criticalAlertCount > 0
                "
                [class.patient-banner__chip--warning]="
                  ctx.criticalAlertCount === 0
                "
                (click)="openTab.emit('alerts')"
              >
                <span class="patient-banner__chip-label"
                  >Clinical alerts ({{ ctx.activeAlertCount }})</span
                >
                <span class="patient-banner__chip-value">
                  @if (ctx.criticalAlertCount > 0) {
                    {{ ctx.criticalAlertCount }} critical
                  } @else {
                    {{ 'emr.s.noneCritical' | translate }}
                  }
                </span>
              </button>
            }

            @if (ctx.isolationRequired) {
              <span class="patient-banner__chip patient-banner__chip--critical">
                <span class="patient-banner__chip-label">{{
                  'emr.s.isolationRequired' | translate
                }}</span>
                <span class="patient-banner__chip-value">{{
                  ctx.isolationReason || 'Precautions in place'
                }}</span>
              </span>
            }

            @if (
              ctx.latestTriageAcuity !== null && ctx.latestTriageAcuity <= 2
            ) {
              <button
                type="button"
                class="patient-banner__chip patient-banner__chip--critical"
                (click)="openTab.emit('triage')"
              >
                <span class="patient-banner__chip-label"
                  >Triage acuity {{ ctx.latestTriageAcuity }}</span
                >
                <span class="patient-banner__chip-value">{{
                  'emr.s.highAcuityPresentation' | translate
                }}</span>
              </button>
            }

            @if (ctx.unacknowledgedCriticalResultCount > 0) {
              <button
                type="button"
                class="patient-banner__chip patient-banner__chip--critical"
                (click)="openTab.emit('labResults')"
              >
                <span class="patient-banner__chip-label">{{
                  'emr.s.criticalResults' | translate
                }}</span>
                <span class="patient-banner__chip-value">
                  {{ ctx.unacknowledgedCriticalResultCount }} awaiting
                  acknowledgement
                </span>
              </button>
            }
          } @else {
            <span class="patient-banner__loading"
              >Clinical context unavailable.</span
            >
          }
        </div>

        <div class="patient-banner__actions">
          <a
            class="patient-banner__link"
            [routerLink]="['/patients', p.id, 'edit']"
            >{{ 'emr.s.demographics' | translate }}</a
          >
          @if (p.confidentialityLevel !== 'Normal' && !breakGlassOpen()) {
            <gl-button
              variant="secondary"
              (pressed)="breakGlassOpen.set(true)"
              >{{ 'emr.s.breakGlassAccess' | translate }}</gl-button
            >
          }
        </div>
      </header>

      @if (breakGlassOpen()) {
        <div class="patient-banner__break-glass">
          <p class="patient-banner__break-glass-warning">
            This chart is classified
            <strong>{{ p.confidentialityLevel }}</strong
            >. Emergency access is recorded against your user account and
            reviewed.
          </p>
          <gl-input
            [label]="
              'emr.s.reasonForBreakGlassAccessRecordedOnTheAuditT' | translate
            "
            [(ngModel)]="breakGlassReason"
            [required]="true"
          />
          <div class="patient-banner__break-glass-actions">
            <gl-button variant="secondary" (pressed)="cancelBreakGlass()">{{
              'emr.s.cancel' | translate
            }}</gl-button>
            <gl-button
              [disabled]="!breakGlassReason.trim()"
              [loading]="recordingBreakGlass()"
              (pressed)="recordBreakGlassAccess(p.id)"
              >{{ 'emr.s.recordAccess' | translate }}</gl-button
            >
          </div>
        </div>
      }
    }
  `,
})
export class PatientHeaderComponent {
  readonly patient = input<Patient | null>(null);
  readonly context = input<PatientChartContext | null>(null);
  readonly loadingContext = input(false);

  readonly openTab = output<string>();

  private readonly patientService = inject(PatientService);
  private readonly toastService = inject(ToastService);

  protected readonly fullName = fullName;
  protected readonly calculateAge = calculateAge;
  protected readonly lengthOfStayDays = lengthOfStayDays;
  protected readonly recordingBreakGlass = signal(false);
  protected readonly breakGlassOpen = signal(false);

  protected breakGlassReason = '';

  protected readonly allergenSummary = computed(() => {
    const names = (this.context()?.activeAllergies ?? []).map(
      (allergy) => allergy.allergen,
    );
    return names.length > 3
      ? `${names.slice(0, 3).join(', ')} +${names.length - 3}`
      : names.join(', ');
  });

  protected readonly worstAllergySeverity = computed(() => {
    const allergies = this.context()?.activeAllergies ?? [];
    const severe = allergies.find(
      (allergy) => severityTone(allergy.severity) === 'danger',
    );
    return severe
      ? `${severe.severity} — ${severe.reactionDescription}`
      : 'No severe reactions recorded';
  });

  protected readonly allergyChipClass = computed(() => {
    const allergies = this.context()?.activeAllergies ?? [];

    if (allergies.length === 0) {
      return 'patient-banner__chip--muted';
    }

    return allergies.some(
      (allergy) => severityTone(allergy.severity) === 'danger',
    )
      ? 'patient-banner__chip--critical'
      : 'patient-banner__chip--warning';
  });

  protected initials(patient: Patient): string {
    return `${patient.firstName.charAt(0)}${patient.lastName.charAt(0)}`.toUpperCase();
  }

  protected bloodTypeLabel(bloodType: string): string {
    return bloodType.replace('Positive', '+').replace('Negative', '−');
  }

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
