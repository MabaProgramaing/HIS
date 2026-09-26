import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { SkeletonComponent } from '@greenland/his-shared';
import { Problem } from '../../problems/problem.models';
import { ProblemService } from '../../problems/problem.service';
import { MedicationOrder } from '../../medication-orders/medication-order.models';
import { MedicationOrderService } from '../../medication-orders/medication-order.service';
import { VitalSigns } from '../../vital-signs/vital-signs.models';
import { VitalSignsService } from '../../vital-signs/vital-signs.service';
import { LaboratoryResult } from '../../laboratory-results/laboratory-result.models';
import { LaboratoryResultService } from '../../laboratory-results/laboratory-result.service';
import { ImagingStudy } from '../../imaging-studies/imaging-study.models';
import { ImagingStudyService } from '../../imaging-studies/imaging-study.service';
import { ClinicalOrder } from '../../clinical-orders/clinical-order.models';
import { ClinicalOrderService } from '../../clinical-orders/clinical-order.service';
import { ClinicalNoteSummary } from '../../clinical-notes/clinical-note.models';
import { ClinicalNoteService } from '../../clinical-notes/clinical-note.service';
import { FollowUp, FollowUpService } from '../../follow-ups/follow-up.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { lengthOfStayDays, PatientChartContext } from '../patient-chart-context.models';
import { BodyMapSummaryComponent } from '../body-map/body-map-summary.component';

interface VitalReading {
  label: string;
  value: string;
  abnormal: boolean;
}

/**
 * Screen 04 -- the patient summary. It answers, without scrolling and without drilling, the
 * questions a clinician opens a chart to ask (spec §12, §98): why is this patient here, what is
 * wrong with them, what are they on, what changed, and what is outstanding.
 *
 * Every section loads independently so one slow area never blocks the rest of the summary
 * (spec §74/§89); the admission, allergy and alert panels reuse the banner's already-fetched
 * chart context instead of issuing their own requests.
 */
@Component({
  selector: 'his-emr-overview-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    TranslatePipe,
    SkeletonComponent,
    SlicePipe,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
    BodyMapSummaryComponent,
  ],
  template: `
    <div class="overview-tab">
      @if (context(); as ctx) {
        @if (ctx.activeAllergies.length > 0 || ctx.criticalAlertCount > 0 || ctx.unacknowledgedCriticalResultCount > 0) {
          <div class="overview-tab__safety">
            @if (ctx.activeAllergies.length > 0) {
              <his-emr-section [heading]="'emr.s.allergies' | translate" [count]="ctx.activeAllergies.length">
                <button section-actions type="button" class="overview-tab__view-all" (click)="openTab.emit('allergies')">
                  View all
                </button>
                <ul class="overview-tab__list">
                  @for (allergy of ctx.activeAllergies; track allergy.id) {
                    <li class="overview-tab__allergy">
                      <span class="overview-tab__allergen">{{ allergy.allergen }}</span>
                      <his-emr-status-badge [value]="allergy.severity" kind="severity" />
                      <span class="overview-tab__meta">{{ allergy.reactionDescription }}</span>
                    </li>
                  }
                </ul>
              </his-emr-section>
            }

            @if (ctx.criticalAlertCount > 0 || ctx.unacknowledgedCriticalResultCount > 0) {
              <his-emr-section [heading]="'emr.s.requiresAttention' | translate">
                <ul class="overview-tab__list">
                  @if (ctx.criticalAlertCount > 0) {
                    <li>
                      <button type="button" class="overview-tab__link" (click)="openTab.emit('alerts')">
                        {{ ctx.criticalAlertCount }} critical clinical alert(s) active
                      </button>
                    </li>
                  }
                  @if (ctx.unacknowledgedCriticalResultCount > 0) {
                    <li>
                      <button type="button" class="overview-tab__link" (click)="openTab.emit('labResults')">
                        {{ ctx.unacknowledgedCriticalResultCount }} critical result(s) awaiting acknowledgement
                      </button>
                    </li>
                  }
                </ul>
              </his-emr-section>
            }
          </div>
        }
      }

      <div class="overview-tab__grid">
        @if (context()?.currentAdmission; as admission) {
          <his-emr-section [heading]="'emr.s.currentAdmission' | translate">
            <button section-actions type="button" class="overview-tab__view-all" (click)="openTab.emit('admissions')">
              View all
            </button>
            <dl class="overview-tab__facts">
              <div><dt>Location</dt><dd>{{ admission.wardName }} · {{ admission.roomCode }} · Bed {{ admission.bedCode }}</dd></div>
              <div><dt>Admitted</dt><dd>{{ admission.admittedAt | slice: 0 : 10 }} (day {{ lengthOfStayDays(admission.admittedAt) + 1 }})</dd></div>
              <div><dt>Type</dt><dd>{{ admission.admissionType }}</dd></div>
              <div><dt>Attending</dt><dd>{{ admission.responsibleProviderName || '—' }}</dd></div>
              @if (admission.admittingDiagnosis) {
                <div><dt>Admitting diagnosis</dt><dd>{{ admission.admittingDiagnosis }}</dd></div>
              }
              @if (admission.plannedDischargeAt) {
                <div><dt>Planned discharge</dt><dd>{{ admission.plannedDischargeAt | slice: 0 : 10 }}</dd></div>
              }
            </dl>
          </his-emr-section>
        }

        <his-emr-section [heading]="'emr.s.activeProblems2' | translate" [count]="loadingProblems() ? null : activeProblems().length">
          <button section-actions type="button" class="overview-tab__view-all" (click)="openTab.emit('problems')">View all</button>
          @if (loadingProblems()) {
            <gl-skeleton />
          } @else if (activeProblems().length === 0) {
            <his-emr-empty
              [message]="'emr.s.noActiveProblemsRecorded' | translate"
              [hint]="'emr.s.theProblemListDrivesContinuityOfCareAddThePa' | translate"
              [actionLabel]="'emr.s.openProblemList' | translate"
              (action)="openTab.emit('problems')"
            />
          } @else {
            <ul class="overview-tab__list">
              @for (problem of activeProblems(); track problem.id) {
                <li>
                  <span class="overview-tab__primary">{{ problem.description }}</span>
                  <span class="overview-tab__meta">{{ problem.chronicity }} · onset {{ problem.onsetDate || 'unknown' }}</span>
                </li>
              }
            </ul>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.activeMedications2' | translate" [count]="loadingMedications() ? null : activeMedications().length">
          <button section-actions type="button" class="overview-tab__view-all" (click)="openTab.emit('medications')">View all</button>
          @if (loadingMedications()) {
            <gl-skeleton />
          } @else if (activeMedications().length === 0) {
            <his-emr-empty
              [message]="'emr.s.noActiveMedications' | translate"
              [actionLabel]="'emr.s.openMedications' | translate"
              (action)="openTab.emit('medications')"
            />
          } @else {
            <ul class="overview-tab__list">
              @for (medication of activeMedications(); track medication.id) {
                <li>
                  <span class="overview-tab__primary">{{ medication.medicationName }}</span>
                  <span class="overview-tab__meta">
                    {{ medication.dose }} · {{ medication.route }} · {{ medication.frequency }}
                  </span>
                </li>
              }
            </ul>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.latestVitalSigns2' | translate" [subtitle]="vitalsRecordedAt()">
          <button section-actions type="button" class="overview-tab__view-all" (click)="openTab.emit('vitals')">Trends</button>
          @if (loadingVitals()) {
            <gl-skeleton />
          } @else if (vitalReadings().length === 0) {
            <his-emr-empty
              [message]="'emr.s.noVitalSignsRecorded' | translate"
              [actionLabel]="'emr.s.recordVitalSigns2' | translate"
              (action)="openTab.emit('vitals')"
            />
          } @else {
            <div class="overview-tab__vitals">
              @for (reading of vitalReadings(); track reading.label) {
                <div class="overview-tab__vital" [class.overview-tab__vital--abnormal]="reading.abnormal">
                  <span class="overview-tab__vital-label">{{ reading.label }}</span>
                  <span class="overview-tab__vital-value">{{ reading.value }}</span>
                </div>
              }
            </div>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.recentLaboratoryResults' | translate">
          <button section-actions type="button" class="overview-tab__view-all" (click)="openTab.emit('labResults')">View all</button>
          @if (loadingLabs()) {
            <gl-skeleton />
          } @else if (recentLabs().length === 0) {
            <his-emr-empty [message]="'emr.s.noLaboratoryResultsRecorded' | translate" />
          } @else {
            <ul class="overview-tab__list">
              @for (result of recentLabs(); track result.id) {
                <li
                  class="overview-tab__result"
                  [class.overview-tab__result--critical]="result.criticalFlag"
                  [class.overview-tab__result--abnormal]="result.abnormalFlag && !result.criticalFlag"
                >
                  <span class="overview-tab__primary">{{ result.testName }}</span>
                  <span class="overview-tab__result-value">
                    {{ resultValue(result) }}
                    @if (result.unit) {
                      {{ result.unit }}
                    }
                  </span>
                  @if (result.criticalFlag) {
                    <his-emr-status-badge value="Critical" />
                  } @else if (result.abnormalFlag) {
                    <his-emr-status-badge value="Abnormal" />
                  }
                  <span class="overview-tab__meta">{{ (result.resultedAt || result.collectedAt) | slice: 0 : 16 }}</span>
                </li>
              }
            </ul>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.recentImaging' | translate">
          <button section-actions type="button" class="overview-tab__view-all" (click)="openTab.emit('imaging')">View all</button>
          @if (loadingImaging()) {
            <gl-skeleton />
          } @else if (recentImaging().length === 0) {
            <his-emr-empty [message]="'emr.s.noImagingStudiesRecorded' | translate" />
          } @else {
            <ul class="overview-tab__list">
              @for (study of recentImaging(); track study.id) {
                <li>
                  <span class="overview-tab__primary">{{ study.modality }} — {{ study.bodyPart }}</span>
                  <his-emr-status-badge [value]="study.status" />
                  <span class="overview-tab__meta">{{ (study.performedAt || study.requestedAt) | slice: 0 : 10 }}</span>
                </li>
              }
            </ul>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.activeOrders' | translate" [count]="loadingOrders() ? null : activeOrders().length">
          <button section-actions type="button" class="overview-tab__view-all" (click)="openTab.emit('orders')">View all</button>
          @if (loadingOrders()) {
            <gl-skeleton />
          } @else if (activeOrders().length === 0) {
            <his-emr-empty [message]="'emr.s.noOrdersAreCurrentlyInFlight' | translate" [actionLabel]="'emr.s.placeAnOrder' | translate" (action)="openTab.emit('orders')" />
          } @else {
            <ul class="overview-tab__list">
              @for (order of activeOrders(); track order.id) {
                <li>
                  <span class="overview-tab__primary">{{ order.orderableName || order.clinicalIndication }}</span>
                  <his-emr-status-badge [value]="order.status" />
                  <span class="overview-tab__meta">{{ order.orderType }} · {{ order.priority }}</span>
                </li>
              }
            </ul>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.recentNotes' | translate">
          <button section-actions type="button" class="overview-tab__view-all" (click)="openTab.emit('clinicalNotes')">View all</button>
          @if (loadingNotes()) {
            <gl-skeleton />
          } @else if (recentNotes().length === 0) {
            <his-emr-empty [message]="'emr.s.noClinicalNotesDocumented' | translate" [actionLabel]="'emr.s.writeANote' | translate" (action)="openTab.emit('clinicalNotes')" />
          } @else {
            <ul class="overview-tab__list">
              @for (note of recentNotes(); track note.id) {
                <li>
                  <span class="overview-tab__primary">{{ note.title }}</span>
                  <his-emr-status-badge [value]="note.status" />
                  <span class="overview-tab__meta">{{ note.noteType }} · {{ note.author }} · {{ note.authoredAt | slice: 0 : 16 }}</span>
                </li>
              }
            </ul>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.upcomingFollowUp' | translate">
          <button section-actions type="button" class="overview-tab__view-all" (click)="openTab.emit('followUps')">View all</button>
          @if (loadingFollowUps()) {
            <gl-skeleton />
          } @else if (upcomingFollowUps().length === 0) {
            <his-emr-empty [message]="'emr.s.noFollowUpPlanned' | translate" [actionLabel]="'emr.s.planFollowUp2' | translate" (action)="openTab.emit('followUps')" />
          } @else {
            <ul class="overview-tab__list">
              @for (followUp of upcomingFollowUps(); track followUp.id) {
                <li>
                  <span class="overview-tab__primary">{{ followUp.specialty }}</span>
                  <his-emr-status-badge [value]="followUp.status" />
                  <span class="overview-tab__meta">{{ followUp.recommendedDate | slice: 0 : 10 }}</span>
                </li>
              }
            </ul>
          }
        </his-emr-section>

        <his-emr-body-map-summary [patientId]="patientId" (openTab)="openTab.emit($event)" />
      </div>
    </div>
  `,
})
export class OverviewTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  readonly context = input<PatientChartContext | null>(null);
  readonly openTab = output<string>();

  private readonly problemService = inject(ProblemService);
  private readonly medicationOrderService = inject(MedicationOrderService);
  private readonly vitalSignsService = inject(VitalSignsService);
  private readonly laboratoryResultService = inject(LaboratoryResultService);
  private readonly imagingStudyService = inject(ImagingStudyService);
  private readonly clinicalOrderService = inject(ClinicalOrderService);
  private readonly clinicalNoteService = inject(ClinicalNoteService);
  private readonly followUpService = inject(FollowUpService);

  protected readonly lengthOfStayDays = lengthOfStayDays;

  protected readonly activeProblems = signal<Problem[]>([]);
  protected readonly activeMedications = signal<MedicationOrder[]>([]);
  protected readonly latestVitals = signal<VitalSigns | null>(null);
  protected readonly recentLabs = signal<LaboratoryResult[]>([]);
  protected readonly recentImaging = signal<ImagingStudy[]>([]);
  protected readonly activeOrders = signal<ClinicalOrder[]>([]);
  protected readonly recentNotes = signal<ClinicalNoteSummary[]>([]);
  protected readonly upcomingFollowUps = signal<FollowUp[]>([]);

  protected readonly loadingProblems = signal(true);
  protected readonly loadingMedications = signal(true);
  protected readonly loadingVitals = signal(true);
  protected readonly loadingLabs = signal(true);
  protected readonly loadingImaging = signal(true);
  protected readonly loadingOrders = signal(true);
  protected readonly loadingNotes = signal(true);
  protected readonly loadingFollowUps = signal(true);

  protected readonly vitalsRecordedAt = computed(() => {
    const vitals = this.latestVitals();
    return vitals ? `recorded ${vitals.recordedAt.slice(0, 16).replace('T', ' ')}` : null;
  });

  protected readonly vitalReadings = computed<VitalReading[]>(() => {
    const vitals = this.latestVitals();

    if (!vitals) {
      return [];
    }

    const abnormal = new Set(vitals.abnormalFlags ?? []);
    const readings: VitalReading[] = [];

    if (vitals.systolicBloodPressure !== null && vitals.diastolicBloodPressure !== null) {
      readings.push({
        label: 'BP',
        value: `${vitals.systolicBloodPressure}/${vitals.diastolicBloodPressure}`,
        abnormal: this.isFlagged(abnormal, 'BloodPressure'),
      });
    }

    if (vitals.heartRate !== null) {
      readings.push({ label: 'HR', value: `${vitals.heartRate}`, abnormal: this.isFlagged(abnormal, 'HeartRate') });
    }

    if (vitals.respiratoryRate !== null) {
      readings.push({
        label: 'RR',
        value: `${vitals.respiratoryRate}`,
        abnormal: this.isFlagged(abnormal, 'RespiratoryRate'),
      });
    }

    if (vitals.temperatureCelsius !== null) {
      readings.push({
        label: 'Temp',
        value: `${vitals.temperatureCelsius} °C`,
        abnormal: this.isFlagged(abnormal, 'Temperature'),
      });
    }

    if (vitals.oxygenSaturation !== null) {
      readings.push({
        label: 'SpO₂',
        value: `${vitals.oxygenSaturation}%`,
        abnormal: this.isFlagged(abnormal, 'OxygenSaturation'),
      });
    }

    if (vitals.painScore !== null) {
      readings.push({ label: 'Pain', value: `${vitals.painScore}/10`, abnormal: vitals.painScore >= 7 });
    }

    if (vitals.bloodGlucose !== null) {
      readings.push({ label: 'Glucose', value: `${vitals.bloodGlucose}`, abnormal: this.isFlagged(abnormal, 'Glucose') });
    }

    if (vitals.bmi !== null) {
      readings.push({ label: 'BMI', value: `${vitals.bmi}`, abnormal: false });
    }

    return readings;
  });

  ngOnInit(): void {
    this.problemService.listForPatient(this.patientId, 'Active').subscribe({
      next: (problems) => {
        this.activeProblems.set(problems);
        this.loadingProblems.set(false);
      },
      error: () => this.loadingProblems.set(false),
    });

    this.medicationOrderService.listForPatient(this.patientId, null, 8, 'Active').subscribe({
      next: (page) => {
        this.activeMedications.set([...page.items]);
        this.loadingMedications.set(false);
      },
      error: () => this.loadingMedications.set(false),
    });

    this.vitalSignsService.getLatestForPatient(this.patientId).subscribe({
      next: (vitals) => {
        this.latestVitals.set(vitals);
        this.loadingVitals.set(false);
      },
      error: () => this.loadingVitals.set(false),
    });

    this.laboratoryResultService.listForPatient(this.patientId, null, 8).subscribe({
      next: (page) => {
        this.recentLabs.set([...page.items]);
        this.loadingLabs.set(false);
      },
      error: () => this.loadingLabs.set(false),
    });

    this.imagingStudyService.listForPatient(this.patientId, null, 5).subscribe({
      next: (page) => {
        this.recentImaging.set([...page.items]);
        this.loadingImaging.set(false);
      },
      error: () => this.loadingImaging.set(false),
    });

    this.clinicalOrderService.listForPatient(this.patientId, null, 20).subscribe({
      next: (page) => {
        this.activeOrders.set(page.items.filter((order) => OPEN_ORDER_STATUSES.has(order.status)).slice(0, 8));
        this.loadingOrders.set(false);
      },
      error: () => this.loadingOrders.set(false),
    });

    this.clinicalNoteService.listForPatient(this.patientId, null, 5).subscribe({
      next: (page) => {
        this.recentNotes.set([...page.items]);
        this.loadingNotes.set(false);
      },
      error: () => this.loadingNotes.set(false),
    });

    this.followUpService.listForPatient(this.patientId).subscribe({
      next: (followUps) => {
        this.upcomingFollowUps.set(
          followUps
            .filter((followUp) => followUp.status === 'Planned' || followUp.status === 'Scheduled')
            .sort((a, b) => a.recommendedDate.localeCompare(b.recommendedDate))
            .slice(0, 5),
        );
        this.loadingFollowUps.set(false);
      },
      error: () => this.loadingFollowUps.set(false),
    });
  }

  protected resultValue(result: LaboratoryResult): string {
    if (result.numericResult !== null) {
      return `${result.numericResult}`;
    }

    return result.textResult ?? '—';
  }

  private isFlagged(flags: Set<string>, measurement: string): boolean {
    return [...flags].some((flag) => flag.toLowerCase().includes(measurement.toLowerCase()));
  }
}

const OPEN_ORDER_STATUSES = new Set(['Placed', 'Accepted', 'Scheduled', 'InProgress']);
