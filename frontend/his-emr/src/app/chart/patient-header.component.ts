import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { calculateAge, fullName, Patient } from '../patients/patient.models';
import { PatientService } from '../patients/patient.service';
import { severityTone } from '../shared/clinical-status';
import {
  lengthOfStayDays,
  PatientChartContext,
} from './patient-chart-context.models';
import { formatDay, initialsOf } from './profile/profile-format';
import { EmrEnumPipe } from '../shared/enum-label';

/**
 * The patient card (Figma "Patient-Profile"): pinned to the top of every chart screen so the
 * clinician can never document against the wrong patient, and never loses sight of what the
 * patient reacts to or what needs acting on now (Master EMR Spec §7, §85).
 *
 * Identity, status and the worst allergy sit on the first line; MRN, then demographics; a row of
 * safety chips appears only when something is actually wrong (isolation, critical alerts or
 * results, a high-acuity triage, an inpatient bed).
 */
@Component({
  selector: 'his-emr-patient-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, 
    TranslatePipe,
    RouterLink,
    FormsModule,
    ButtonComponent,
    InputComponent,
  ],
  template: `
    <a class="pcard-back" routerLink="/patients">
      <span class="pcard-back__arrow" aria-hidden="true"
        ><i class="pi pi-arrow-left"></i
      ></span>
      <span class="pcard-back__text">
        <strong>{{ 'emr.s.backToPatients' | translate }}</strong>
        <small>{{ 'emr.s.profileSubtitle' | translate }}</small>
      </span>
    </a>

    @if (patient(); as p) {
      <header class="pcard" [class.pcard--deceased]="p.isDeceased">
        <span class="pcard__avatar" aria-hidden="true">{{ initials() }}</span>

        <div class="pcard__main">
          <div class="pcard__title">
            <h1 class="pcard__name">{{ fullName(p) }}</h1>
            @if (p.arabicName) {
              <span class="pcard__name-ar gl-rtl-field">{{
                p.arabicName
              }}</span>
            }

            @if (p.isDeceased) {
              <span class="pcard__pill pcard__pill--neutral">{{
                'emr.s.deceased' | translate
              }}</span>
            } @else if (p.isActive) {
              <span class="pcard__pill pcard__pill--active">{{
                'emr.s.active' | translate
              }}</span>
            } @else {
              <span class="pcard__pill pcard__pill--neutral">{{
                'emr.s.inactive' | translate
              }}</span>
            }

            @if (allergyPill(); as allergy) {
              <button
                type="button"
                class="pcard__pill pcard__pill--danger"
                (click)="openTab.emit('allergies')"
              >
                <i class="pi pi-exclamation-triangle" aria-hidden="true"></i>
                {{ 'emr.s.allergyPill' | translate: allergy }}
              </button>
            }
            @if (p.isVip) {
              <span class="pcard__pill pcard__pill--warning"
                ><i class="pi pi-star-fill" aria-hidden="true"></i>VIP</span
              >
            }
            @if (p.confidentialityLevel !== 'Normal') {
              <span class="pcard__pill pcard__pill--danger"
                ><i class="pi pi-lock" aria-hidden="true"></i
                >{{ p.confidentialityLevel | emrEnum }}</span
              >
            }
          </div>

          <span class="pcard__mrn">MRN: {{ p.mrn }}</span>

          <ul class="pcard__meta" role="list">
            <li>
              <i class="pi pi-user" aria-hidden="true"></i
              >{{ 'emr.s.sex' + p.biologicalSex | translate }}
            </li>
            <li>
              <i class="pi pi-calendar" aria-hidden="true"></i>
              {{
                'emr.s.ageYears'
                  | translate: { age: calculateAge(p.dateOfBirth) }
              }}
              <span class="pcard__meta-soft"
                >({{ formatDay(p.dateOfBirth, lang()) }})</span
              >
            </li>
            @if (p.phoneNumber) {
              <li>
                <i class="pi pi-phone" aria-hidden="true"></i
                ><span dir="ltr">{{ p.phoneNumber }}</span>
              </li>
            }
            @if (location(); as where) {
              <li>
                <i class="pi pi-map-marker" aria-hidden="true"></i>{{ where }}
              </li>
            }
            @if (p.bloodType !== 'Unknown') {
              <li>
                <i class="pi pi-heart" aria-hidden="true"></i
                >{{ bloodTypeLabel(p.bloodType) }}
              </li>
            }
          </ul>

          @if (context(); as ctx) {
            @if (hasSafetyChips()) {
              <div class="pcard__alerts">
                @if (ctx.currentAdmission; as admission) {
                  <button
                    type="button"
                    class="pcard__chip pcard__chip--info"
                    (click)="openTab.emit('admissions')"
                  >
                    <i class="pi pi-building" aria-hidden="true"></i>
                    {{ admission.wardName }} · {{ admission.roomCode }}/{{
                      admission.bedCode
                    }}
                    ·
                    {{
                      'emr.s.stayDay'
                        | translate
                          : { day: lengthOfStayDays(admission.admittedAt) + 1 }
                    }}
                  </button>
                }
                @if (ctx.isolationRequired) {
                  <span class="pcard__chip pcard__chip--danger">
                    <i class="pi pi-shield" aria-hidden="true"></i
                    >{{ 'emr.s.isolationRequired' | translate }}
                    @if (ctx.isolationReason) {
                      · {{ ctx.isolationReason }}
                    }
                  </span>
                }
                @if (ctx.criticalAlertCount > 0) {
                  <button
                    type="button"
                    class="pcard__chip pcard__chip--danger"
                    (click)="openTab.emit('alerts')"
                  >
                    <i class="pi pi-bell" aria-hidden="true"></i
                    >{{
                      'emr.s.criticalAlertsCount'
                        | translate: { count: ctx.criticalAlertCount }
                    }}
                  </button>
                }
                @if (ctx.unacknowledgedCriticalResultCount > 0) {
                  <button
                    type="button"
                    class="pcard__chip pcard__chip--danger"
                    (click)="openTab.emit('labResults')"
                  >
                    <i class="pi pi-flag" aria-hidden="true"></i
                    >{{
                      'emr.s.criticalResultsCount'
                        | translate
                          : { count: ctx.unacknowledgedCriticalResultCount }
                    }}
                  </button>
                }
                @if (
                  ctx.latestTriageAcuity !== null && ctx.latestTriageAcuity <= 2
                ) {
                  <button
                    type="button"
                    class="pcard__chip pcard__chip--danger"
                    (click)="openTab.emit('triage')"
                  >
                    <i class="pi pi-exclamation-circle" aria-hidden="true"></i
                    >{{
                      'emr.s.triageAcuity'
                        | translate: { level: ctx.latestTriageAcuity }
                    }}
                  </button>
                }
              </div>
            }
          }
        </div>

        <div class="pcard__actions">
          <a class="pcard__edit" [routerLink]="['/patients', p.id, 'edit']">
            <i class="pi pi-pencil" aria-hidden="true"></i
            >{{ 'emr.s.editPatient' | translate }}
          </a>
          @if (canBook()) {
            <a class="pcard__print" routerLink="/appointments/book" [queryParams]="{ patientId: p.id }">
              <i class="pi pi-calendar-plus" aria-hidden="true"></i>
              {{ 'emr.s.bookAppointment' | translate }}
            </a>
          }
          @if (canAdmit()) {
            <button type="button" class="pcard__print" (click)="openTab.emit('admissions')">
              <i class="pi pi-building" aria-hidden="true"></i>
              {{ (context()?.currentAdmission ? 'emr.s.changeBed' : 'emr.s.admitAssignBed') | translate }}
            </button>
          }
          <button
            type="button"
            class="pcard__print"
            [disabled]="printing()"
            (click)="print.emit()"
          >
            <i
              class="pi"
              [class.pi-print]="!printing()"
              [class.pi-spinner]="printing()"
              [class.pi-spin]="printing()"
              aria-hidden="true"
            ></i>
            {{ 'emr.s.printSummary' | translate }}
          </button>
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
        <div class="pcard-break-glass">
          <p class="pcard-break-glass__warning">
            This chart is classified
            <strong>{{ p.confidentialityLevel | emrEnum }}</strong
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
          <div class="pcard-break-glass__actions">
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
  styleUrl: './patient-header.component.scss',
})
export class PatientHeaderComponent {
  readonly patient = input<Patient | null>(null);
  readonly context = input<PatientChartContext | null>(null);
  readonly loadingContext = input(false);
  readonly printing = input(false);

  readonly openTab = output<string>();
  readonly print = output<void>();

  private readonly patientService = inject(PatientService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);

  /** Admitting and moving beds is an ADT right, not a demographics one. */
  protected readonly canAdmit = computed(() => this.permissionService.hasPermission('emr:adt:write'));
  protected readonly canBook = computed(() => this.permissionService.hasPermission('emr:appointments:write'));

  protected readonly fullName = fullName;
  protected readonly calculateAge = calculateAge;
  protected readonly lengthOfStayDays = lengthOfStayDays;
  protected readonly formatDay = formatDay;
  protected readonly recordingBreakGlass = signal(false);
  protected readonly breakGlassOpen = signal(false);

  protected breakGlassReason = '';

  protected readonly lang = computed(() => this.translate.currentLang());

  protected readonly initials = computed(() =>
    initialsOf(this.patient()?.firstName, this.patient()?.lastName),
  );

  protected readonly location = computed(() => {
    const patient = this.patient();
    return patient
      ? [patient.city, patient.country].filter(Boolean).join(' - ')
      : '';
  });

  /** The allergy to lead with: the most severe, so a mild one never hides an anaphylaxis. */
  protected readonly allergyPill = computed(() => {
    const allergies = this.context()?.activeAllergies ?? [];

    if (allergies.length === 0) {
      return null;
    }

    const worst =
      allergies.find(
        (allergy) => severityTone(allergy.severity) === 'danger',
      ) ?? allergies[0];
    const more = allergies.length > 1 ? ` +${allergies.length - 1}` : '';
    return { allergen: worst.allergen + more, severity: worst.severity };
  });

  protected readonly hasSafetyChips = computed(() => {
    const ctx = this.context();
    return (
      !!ctx &&
      (ctx.currentAdmission !== null ||
        ctx.isolationRequired ||
        ctx.criticalAlertCount > 0 ||
        ctx.unacknowledgedCriticalResultCount > 0 ||
        (ctx.latestTriageAcuity !== null && ctx.latestTriageAcuity <= 2))
    );
  });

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
