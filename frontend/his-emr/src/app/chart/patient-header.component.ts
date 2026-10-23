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
import { Router, RouterLink } from '@angular/router';
import { MenuModule } from 'primeng/menu';
import { MenuItem } from 'primeng/api';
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
 * The patient banner, pinned to the top of every chart screen so the clinician can never document
 * against the wrong patient, and never loses sight of what the patient reacts to or what needs
 * acting on now (Master EMR Spec §7, §85).
 *
 * Kept to two short lines so it can stay pinned without eating the screen: the name and any status
 * that changes how the chart is handled (deceased, inactive, VIP, confidential); then MRN,
 * demographics and where the patient is right now. Safety chips (the worst allergy, isolation,
 * critical alerts or results, a high-acuity triage) appear only when something is actually wrong.
 * Everything one does *to* the patient sits behind a single Actions menu.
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
    MenuModule,
  ],
  template: `
    @if (patient(); as p) {
      <header class="pcard" [class.pcard--deceased]="p.isDeceased">
        <a
          class="pcard__back"
          routerLink="/patients"
          [attr.aria-label]="'emr.s.backToPatients' | translate"
          [attr.title]="'emr.s.backToPatients' | translate"
        >
          <i class="pi pi-arrow-left" aria-hidden="true"></i>
        </a>

        <span class="pcard__avatar" aria-hidden="true">{{ initials() }}</span>

        <div class="pcard__id">
          <div class="pcard__title">
            <h1 class="pcard__name">{{ fullName(p) }}</h1>
            @if (p.arabicName) {
              <span class="pcard__name-ar gl-rtl-field">{{ p.arabicName }}</span>
            }
            @if (p.isDeceased) {
              <span class="pcard__pill pcard__pill--neutral">{{ 'emr.s.deceased' | translate }}</span>
            } @else if (!p.isActive) {
              <span class="pcard__pill pcard__pill--neutral">{{ 'emr.s.inactive' | translate }}</span>
            }
            @if (p.isVip) {
              <span class="pcard__pill pcard__pill--warning"><i class="pi pi-star-fill" aria-hidden="true"></i>VIP</span>
            }
            @if (p.confidentialityLevel !== 'Normal') {
              <span class="pcard__pill pcard__pill--danger"
                ><i class="pi pi-lock" aria-hidden="true"></i>{{ p.confidentialityLevel | emrEnum }}</span
              >
            }
          </div>

          <ul class="pcard__meta" role="list">
            <li class="pcard__mrn">MRN {{ p.mrn }}</li>
            <li>{{ 'emr.s.sex' + p.biologicalSex | translate }}</li>
            <li [attr.title]="formatDay(p.dateOfBirth, lang())">
              {{ 'emr.s.ageYears' | translate: { age: calculateAge(p.dateOfBirth) } }}
            </li>
            @if (p.bloodType !== 'Unknown') {
              <li>{{ bloodTypeLabel(p.bloodType) }}</li>
            }
            @if (p.phoneNumber) {
              <li><span dir="ltr">{{ p.phoneNumber }}</span></li>
            }
          </ul>

          @if (context()?.currentAdmission; as admission) {
            <button type="button" class="pcard__where" (click)="openTab.emit('admissions')">
              <i class="pi pi-building" aria-hidden="true"></i>
              {{ admission.wardName }} · {{ admission.roomCode }}/{{ admission.bedCode }} ·
              {{ 'emr.s.stayDay' | translate: { day: lengthOfStayDays(admission.admittedAt) + 1 } }}
            </button>
          } @else if (currentVisit(); as visit) {
            <button type="button" class="pcard__where" (click)="openTab.emit('encounters')">
              <i class="pi pi-clipboard" aria-hidden="true"></i>{{ visit }}
            </button>
          }
        </div>

        <div class="pcard__alerts">
          @if (allergyPill(); as allergy) {
            <button type="button" class="pcard__chip pcard__chip--danger" (click)="openTab.emit('allergies')">
              <i class="pi pi-exclamation-triangle" aria-hidden="true"></i>
              {{ 'emr.s.allergyPill' | translate: allergy }}
            </button>
          }
          @if (context(); as ctx) {
            @if (ctx.isolationRequired) {
              <span class="pcard__chip pcard__chip--danger">
                <i class="pi pi-shield" aria-hidden="true"></i>{{ 'emr.s.isolationRequired' | translate }}
                @if (ctx.isolationReason) {
                  · {{ ctx.isolationReason }}
                }
              </span>
            }
            @if (ctx.criticalAlertCount > 0) {
              <button type="button" class="pcard__chip pcard__chip--danger" (click)="openTab.emit('alerts')">
                <i class="pi pi-bell" aria-hidden="true"></i
                >{{ 'emr.s.criticalAlertsCount' | translate: { count: ctx.criticalAlertCount } }}
              </button>
            }
            @if (ctx.unacknowledgedCriticalResultCount > 0) {
              <button type="button" class="pcard__chip pcard__chip--danger" (click)="openTab.emit('labResults')">
                <i class="pi pi-flag" aria-hidden="true"></i
                >{{ 'emr.s.criticalResultsCount' | translate: { count: ctx.unacknowledgedCriticalResultCount } }}
              </button>
            }
            @if (ctx.latestTriageAcuity !== null && ctx.latestTriageAcuity <= 2) {
              <button type="button" class="pcard__chip pcard__chip--danger" (click)="openTab.emit('triage')">
                <i class="pi pi-exclamation-circle" aria-hidden="true"></i
                >{{ 'emr.s.triageAcuity' | translate: { level: ctx.latestTriageAcuity } }}
              </button>
            }
          }
        </div>

        <div class="pcard__actions">
          <button
            type="button"
            class="pcard__actions-button"
            aria-haspopup="menu"
            [attr.aria-expanded]="actionsOpen()"
            (click)="actionsMenu.toggle($event)"
          >
            {{ 'emr.chart.actions' | translate }}
            <i class="pi pi-chevron-down" aria-hidden="true"></i>
          </button>
          <p-menu
            #actionsMenu
            [model]="actions()"
            [popup]="true"
            appendTo="body"
            (onShow)="actionsOpen.set(true)"
            (onHide)="actionsOpen.set(false)"
          />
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
  private readonly router = inject(Router);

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

  /** The open visit when the patient is not in a bed: its department and clinician. */
  protected readonly currentVisit = computed(() => {
    const encounter = this.context()?.currentEncounter;
    if (!encounter) {
      return '';
    }
    const department =
      (this.lang() === 'ar' ? encounter.departmentNameAr : encounter.departmentNameEn) ??
      encounter.departmentNameEn ??
      encounter.department;
    return [department, encounter.providerName].filter(Boolean).join(' · ');
  });

  protected readonly actionsOpen = signal(false);

  /**
   * The Actions menu: what is done to the patient record itself, then shortcuts to the chart
   * sections where the everyday entries are made. Each entry only appears for a user who may do it.
   */
  protected readonly actions = computed<MenuItem[]>(() => {
    this.lang();
    const patient = this.patient();
    if (!patient) {
      return [];
    }
    const t = (key: string) => this.translate.instant(key);
    const can = (permission: string) => this.permissionService.hasPermission(permission);
    const open = (tab: string) => () => this.openTab.emit(tab);

    const record: MenuItem[] = [
      { label: t('emr.chart.recordVitals'), icon: 'pi pi-heart', command: open('vitals'), visible: can('emr:vitals:write') },
      { label: t('emr.chart.newOrder'), icon: 'pi pi-file-check', command: open('orders'), visible: can('emr:orders:write') },
      { label: t('emr.chart.prescribe'), icon: 'pi gl-pi-pill', command: open('medications'), visible: can('emr:medications:write') },
      {
        label: t('emr.chart.recordOutcome'),
        icon: 'pi pi-chart-line',
        command: open('outcomeMeasures'),
        visible: can('emr:outcome-measures:write'),
      },
      { label: t('emr.chart.writeNote'), icon: 'pi pi-pencil', command: open('clinicalNotes'), visible: can('emr:clinical-notes:write') },
      { label: t('emr.chart.planFollowUp'), icon: 'pi pi-calendar-plus', command: open('followUps'), visible: can('emr:follow-ups:write') },
    ];

    const patientItems: MenuItem[] = [
      { label: t('emr.s.editPatient'), icon: 'pi pi-user-edit', command: () => this.router.navigate(['/patients', patient.id, 'edit']) },
      {
        label: t('emr.s.bookAppointment'),
        icon: 'pi pi-calendar',
        visible: this.canBook(),
        command: () => this.router.navigate(['/appointments/book'], { queryParams: { patientId: patient.id } }),
      },
      {
        label: t(this.context()?.currentAdmission ? 'emr.s.changeBed' : 'emr.s.admitAssignBed'),
        icon: 'pi pi-building',
        visible: this.canAdmit(),
        command: open('admissions'),
      },
      { label: t('emr.s.printSummary'), icon: 'pi pi-print', disabled: this.printing(), command: () => this.print.emit() },
      {
        label: t('emr.s.breakGlassAccess'),
        icon: 'pi pi-lock-open',
        visible: patient.confidentialityLevel !== 'Normal' && !this.breakGlassOpen(),
        command: () => this.breakGlassOpen.set(true),
      },
    ];

    return [
      ...(record.some((item) => item.visible) ? [{ label: t('emr.chart.recordActions'), items: record }] : []),
      { label: t('emr.chart.patientActions'), items: patientItems },
    ];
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
