import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  ChangeDetectionStrategy,
  Component,
  Input,
  OnInit,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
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
import { ClinicalNoteSummary } from '../../clinical-notes/clinical-note.models';
import { ClinicalNoteService } from '../../clinical-notes/clinical-note.service';
import { FollowUp, FollowUpService } from '../../follow-ups/follow-up.service';
import { CarePlan } from '../../care-plans/care-plan.models';
import { CarePlanService } from '../../care-plans/care-plan.service';
import { Referral } from '../../referrals/referral.models';
import { ReferralService } from '../../referrals/referral.service';
import {
  lengthOfStayDays,
  PatientChartContext,
} from '../patient-chart-context.models';
import { EncounterCardComponent } from '../profile/encounter-card.component';
import { InjuryCardComponent } from '../profile/injury-card.component';
import {
  ProgressSnippet,
  TreatmentCardComponent,
} from '../profile/treatment-card.component';
import {
  HighlightRow,
  HighlightsCardComponent,
} from '../profile/highlights-card.component';
import { VitalsCardComponent } from '../profile/vitals-card.component';
import {
  RailItem,
  RailListCardComponent,
  RailTone,
} from '../profile/rail-list-card.component';
import { EmrEnumPipe } from '../../shared/enum-label';
import { EmrWhenPipe } from '../../shared/local-time';
import { PermissionService } from '@greenland/his-shared';
import { OutcomesCardComponent } from '../profile/outcomes-card.component';
import { OutcomeInstrumentEntry, OutcomeMeasure } from '../../outcome-measures/outcome-measure.models';
import { OutcomeMeasureService } from '../../outcome-measures/outcome-measure.service';

/**
 * Screen 04 -- the patient profile overview (Figma "Patient-Profile"). It answers, without
 * drilling, the questions a clinician opens a chart to ask (spec §12, §98): why is the patient here
 * (the encounter and the injury), what is being done (treatment and follow-up), and what changed or
 * matters on sight (the right rail: highlights, vitals, tests, medications, allergies).
 *
 * Every source loads independently so one slow or forbidden area never blocks the rest (spec
 * §74/§89); the encounter, admission and allergy cards reuse the banner's chart context.
 */
@Component({
  selector: 'his-emr-overview-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, 
    TranslatePipe,
    EncounterCardComponent,
    InjuryCardComponent,
    TreatmentCardComponent,
    HighlightsCardComponent,
    VitalsCardComponent,
    RailListCardComponent,
    OutcomesCardComponent,
  ],
  template: `
    <div class="profile">
      <div class="profile__main">
        @if (context()?.currentAdmission; as admission) {
          <section class="pf-card">
            <header class="pf-card__head">
              <span class="pf-badge" aria-hidden="true"
                ><i class="pi pi-building"></i
              ></span>
              <h2 class="pf-card__title">
                {{ 'emr.s.currentAdmission' | translate }}
              </h2>
              <span class="pf-card__end">
                <button
                  type="button"
                  class="pf-outline"
                  (click)="openTab.emit('admissions')"
                >
                  {{ 'emr.s.viewDetails' | translate }}
                </button>
              </span>
            </header>
            <dl class="profile__facts">
              <div>
                <dt>{{ 'emr.s.location' | translate }}</dt>
                <dd>
                  {{ admission.wardName }} · {{ admission.roomCode }} ·
                  {{ admission.bedCode }}
                </dd>
              </div>
              <div>
                <dt>{{ 'emr.s.admitted' | translate }}</dt>
                <dd>
                  {{ admission.admittedAt | emrWhen: 'date' }} ({{
                    'emr.s.stayDay'
                      | translate
                        : { day: lengthOfStayDays(admission.admittedAt) + 1 }
                  }})
                </dd>
              </div>
              <div>
                <dt>{{ 'emr.s.type' | translate }}</dt>
                <dd>{{ admission.admissionType | emrEnum }}</dd>
              </div>
              <div>
                <dt>{{ 'emr.s.attendingPhysician' | translate }}</dt>
                <dd>{{ admission.responsibleProviderName || '—' }}</dd>
              </div>
            </dl>
          </section>
        }

        <his-emr-encounter-card
          [encounter]="context()?.currentEncounter ?? null"
          [nextFollowUp]="nextFollowUp()"
          (openTab)="openTab.emit($event)"
        />

        <his-emr-injury-card
          [patientId]="patientId"
          [encounterId]="context()?.currentEncounter?.id ?? null"
          (openTab)="openTab.emit($event)"
        />

        <his-emr-treatment-card
          [carePlans]="carePlans()"
          [nextFollowUp]="nextFollowUp()"
          [progress]="progress()"
          (openTab)="openTab.emit($event)"
        />
      </div>

      <aside class="profile__rail">
        <his-emr-highlights-card
          [rows]="highlights()"
          (openTab)="openTab.emit($event)"
        />

        <his-emr-vitals-card
          [vitals]="latestVitals()"
          (openTab)="openTab.emit($event)"
        />

        @if (canReadOutcomes()) {
          <his-emr-outcomes-card
            [instruments]="outcomeInstruments()"
            [measures]="outcomeMeasures()"
            (openTab)="openTab.emit($event)"
          />
        }

        <his-emr-rail-list-card
          titleKey="emr.s.recentTestsImaging"
          icon="pi-file-check"
          itemIcon="pi-image"
          tab="imaging"
          emptyKey="emr.s.noTestsOrImaging"
          [items]="tests()"
          (openTab)="openTab.emit($event)"
        />

        <his-emr-rail-list-card
          titleKey="emr.s.medications"
          icon="gl-pi-pill"
          itemIcon="gl-pi-pill"
          tab="medications"
          addKey="emr.s.addMedications"
          emptyKey="emr.s.noActiveMedications"
          [items]="medications()"
          (openTab)="openTab.emit($event)"
        />

        <his-emr-rail-list-card
          titleKey="emr.s.allergy"
          itemIcon="pi-exclamation-circle"
          tab="allergies"
          emptyKey="emr.s.noKnownAllergies"
          [danger]="true"
          [items]="allergies()"
          (openTab)="openTab.emit($event)"
        />

        <p class="profile__secure">
          <span
            class="pf-badge pf-badge--sm pf-badge--success"
            aria-hidden="true"
            ><i class="pi pi-verified"></i
          ></span>
          {{ 'emr.s.profileSecureNote' | translate }}
        </p>
      </aside>
    </div>
  `,
  styles: `
    .profile {
      display: grid;
      grid-template-columns: minmax(0, 707fr) minmax(300px, 359fr);
      align-items: start;
      gap: 20px;
    }

    .profile__main,
    .profile__rail {
      display: flex;
      flex-direction: column;
      gap: 20px;
      min-width: 0;
    }

    .profile__rail {
      gap: 16px;
    }

    .profile__facts {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(130px, 1fr));
      gap: var(--gl-space-3) var(--gl-space-5);
      margin: 0;

      dt {
        color: var(--gl-color-text-muted);
        font-size: 14px;
        font-weight: 500;
      }

      dd {
        margin: 4px 0 0;
        font-size: 12px;
        font-weight: 600;
      }
    }

    .profile__secure {
      display: flex;
      align-items: center;
      gap: 10px;
      margin: 0;
      padding: 12px 20px;
      border-radius: 10px;
      background: color-mix(in srgb, var(--gl-color-success) 7%, transparent);
      color: var(--gl-color-text);
      font-size: 12px;
      line-height: 22px;
    }

    @media (max-width: 1100px) {
      .profile {
        grid-template-columns: minmax(0, 1fr);
      }
    }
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
  private readonly clinicalNoteService = inject(ClinicalNoteService);
  private readonly followUpService = inject(FollowUpService);
  private readonly carePlanService = inject(CarePlanService);
  private readonly referralService = inject(ReferralService);
  private readonly translate = inject(TranslateService);
  private readonly outcomeMeasureService = inject(OutcomeMeasureService);
  private readonly permissionService = inject(PermissionService);

  protected readonly canReadOutcomes = computed(() => this.permissionService.hasPermission('emr:outcome-measures:read'));
  protected readonly outcomeInstruments = signal<OutcomeInstrumentEntry[]>([]);
  protected readonly outcomeMeasures = signal<OutcomeMeasure[]>([]);

  protected readonly lengthOfStayDays = lengthOfStayDays;

  protected readonly activeProblems = signal<Problem[]>([]);
  protected readonly activeMedications = signal<MedicationOrder[]>([]);
  protected readonly latestVitals = signal<VitalSigns | null>(null);
  protected readonly recentLabs = signal<LaboratoryResult[]>([]);
  protected readonly recentImaging = signal<ImagingStudy[]>([]);
  protected readonly recentNotes = signal<ClinicalNoteSummary[]>([]);
  protected readonly followUps = signal<FollowUp[]>([]);
  protected readonly carePlans = signal<CarePlan[]>([]);
  protected readonly openReferrals = signal<Referral[]>([]);

  /** The soonest follow-up still to happen. */
  protected readonly nextFollowUp = computed(
    () =>
      this.followUps()
        .filter(
          (followUp) =>
            followUp.status === 'Planned' || followUp.status === 'Scheduled',
        )
        .sort((a, b) =>
          a.recommendedDate.localeCompare(b.recommendedDate),
        )[0] ?? null,
  );

  /** A care plan's recorded progress wins over a note title: it says how the patient is doing. */
  protected readonly progress = computed<ProgressSnippet | null>(() => {
    const withProgress = this.carePlans().find((plan) => plan.progress);

    if (withProgress?.progress) {
      return { text: withProgress.progress, at: withProgress.reviewDate };
    }

    const note = this.recentNotes()[0];
    return note ? { text: note.title, at: note.authoredAt } : null;
  });

  protected readonly highlights = computed<HighlightRow[]>(() => {
    const problems = this.activeProblems();
    const note = this.recentNotes()[0];
    const lab = this.recentLabs()[0];
    const referrals = this.openReferrals();

    return [
      {
        key: 'problems',
        labelKey: 'emr.s.activeProblems',
        icon: 'pi-exclamation-circle',
        tone: 'danger',
        count: problems.length,
        detail: problems[0]?.description ?? null,
        status: null,
        at: problems[0]?.onsetDate ?? null,
        tab: 'problems',
      },
      {
        key: 'notes',
        labelKey: 'emr.s.latestNotes',
        icon: 'pi-file-edit',
        tone: 'info',
        count: null,
        detail: note?.title ?? null,
        status: null,
        at: note?.authoredAt ?? null,
        tab: 'clinicalNotes',
      },
      {
        key: 'results',
        labelKey: 'emr.s.latestResults',
        icon: 'pi-file-check',
        tone: 'info',
        count: null,
        detail: lab?.testName ?? null,
        status: lab
          ? lab.criticalFlag
            ? { labelKey: 'emr.s.critical', tone: 'danger' }
            : lab.abnormalFlag
              ? { labelKey: 'emr.s.abnormal', tone: 'warning' }
              : { labelKey: 'emr.s.normal', tone: 'success' }
          : null,
        at: lab ? (lab.resultedAt ?? lab.collectedAt) : null,
        tab: 'labResults',
      },
      {
        key: 'referrals',
        labelKey: 'emr.s.openReferrals',
        icon: 'pi-share-alt',
        tone: 'info',
        count: referrals.length,
        detail: referrals[0]?.specialty ?? null,
        status: null,
        at: referrals[0]?.referredAt ?? null,
        tab: 'referrals',
      },
    ];
  });

  /** The newest imaging and laboratory results together, newest first, two of each at most. */
  protected readonly tests = computed<RailItem[]>(() => {
    const imaging: RailItem[] = this.recentImaging()
      .slice(0, 2)
      .map((study) => ({
        id: study.id,
        title: `${study.modality} — ${study.bodyPart}`,
        detail: null,
        at: study.performedAt ?? study.requestedAt,
        status: { label: study.status, tone: 'info' },
        tab: 'imaging',
        icon: 'pi-image',
      }));

    const labs: RailItem[] = this.recentLabs()
      .slice(0, 2)
      .map((result) => ({
        id: result.id,
        title: result.testName,
        detail:
          result.numericResult !== null
            ? `${result.numericResult} ${result.unit ?? ''}`.trim()
            : result.textResult,
        at: result.resultedAt ?? result.collectedAt,
        status: result.criticalFlag
          ? { label: this.translate.instant('emr.s.critical'), tone: 'danger' }
          : result.abnormalFlag
            ? {
                label: this.translate.instant('emr.s.abnormal'),
                tone: 'warning',
              }
            : {
                label: this.translate.instant('emr.s.normal'),
                tone: 'success',
              },
        tab: 'labResults',
        icon: 'pi-chart-bar',
      }));

    return [...imaging, ...labs].sort((a, b) =>
      (b.at ?? '').localeCompare(a.at ?? ''),
    );
  });

  protected readonly medications = computed<RailItem[]>(() =>
    this.activeMedications()
      .slice(0, 4)
      .map((medication) => ({
        id: medication.id,
        title: [medication.medicationName, medication.strength]
          .filter(Boolean)
          .join(' '),
        detail: [medication.dose, medication.frequency]
          .filter(Boolean)
          .join(' · '),
        at: null,
        status: { label: medication.status, tone: 'solid' as RailTone },
      })),
  );

  protected readonly allergies = computed<RailItem[]>(() =>
    (this.context()?.activeAllergies ?? []).map((allergy) => {
      // Every allergy is a safety warning, so every pill is red -- the severity is the words on it.
      return {
        id: allergy.id,
        title: allergy.allergen,
        detail: allergy.reactionDescription,
        at: null,
        status: { label: allergy.severity, tone: 'danger' as RailTone },
      };
    }),
  );

  ngOnInit(): void {
    if (this.canReadOutcomes()) {
      this.outcomeMeasureService.instruments().subscribe({
        next: (instruments) => this.outcomeInstruments.set(instruments),
        error: () => this.outcomeInstruments.set([]),
      });
      this.outcomeMeasureService.forPatient(this.patientId).subscribe({
        next: (measures) => this.outcomeMeasures.set(measures),
        error: () => this.outcomeMeasures.set([]),
      });
    }

    this.problemService.listForPatient(this.patientId, 'Active').subscribe({
      next: (problems) => this.activeProblems.set(problems),
      error: () => this.activeProblems.set([]),
    });

    this.medicationOrderService
      .listForPatient(this.patientId, null, 8, 'Active')
      .subscribe({
        next: (page) => this.activeMedications.set([...page.items]),
        error: () => this.activeMedications.set([]),
      });

    this.vitalSignsService.getLatestForPatient(this.patientId).subscribe({
      next: (vitals) => this.latestVitals.set(vitals),
      error: () => this.latestVitals.set(null),
    });

    this.laboratoryResultService
      .listForPatient(this.patientId, null, 5)
      .subscribe({
        next: (page) => this.recentLabs.set([...page.items]),
        error: () => this.recentLabs.set([]),
      });

    this.imagingStudyService.listForPatient(this.patientId, null, 5).subscribe({
      next: (page) => this.recentImaging.set([...page.items]),
      error: () => this.recentImaging.set([]),
    });

    this.clinicalNoteService.listForPatient(this.patientId, null, 5).subscribe({
      next: (page) => this.recentNotes.set([...page.items]),
      error: () => this.recentNotes.set([]),
    });

    this.followUpService.listForPatient(this.patientId).subscribe({
      next: (followUps) => this.followUps.set(followUps),
      error: () => this.followUps.set([]),
    });

    this.carePlanService
      .listForPatient(this.patientId, null, 10, 'Active')
      .subscribe({
        next: (page) => this.carePlans.set([...page.items]),
        error: () => this.carePlans.set([]),
      });

    this.referralService.listForPatient(this.patientId, null, 10).subscribe({
      next: (page) =>
        this.openReferrals.set(
          page.items.filter(
            (referral) =>
              referral.status === 'Pending' || referral.status === 'Accepted',
          ),
        ),
      error: () => this.openReferrals.set([]),
    });
  }
}
