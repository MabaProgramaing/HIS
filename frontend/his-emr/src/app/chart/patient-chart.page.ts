import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { translateLabel } from '../shared/i18n.util';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin } from 'rxjs';
import {
  AppShellLayoutComponent,
  AuthService,
  PermissionService,
  PrintableDocumentComponent,
  ToastService,
} from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { calculateAge, fullName, Patient } from '../patients/patient.models';
import { PatientService } from '../patients/patient.service';
import { Allergy } from '../allergies/allergy.models';
import { AllergyService } from '../allergies/allergy.service';
import { Problem } from '../problems/problem.models';
import { ProblemService } from '../problems/problem.service';
import { MedicationOrder } from '../medication-orders/medication-order.models';
import { MedicationOrderService } from '../medication-orders/medication-order.service';
import { VitalSigns } from '../vital-signs/vital-signs.models';
import { VitalSignsService } from '../vital-signs/vital-signs.service';
import { PatientHeaderComponent } from './patient-header.component';
import { PatientChartContext } from './patient-chart-context.models';
import { CHART_GROUPS, ChartTab, isChartTab, tabAppliesToSex } from './chart-navigation';
import { defaultFavoritesFor, favoritesStorageKey, readFavorites, writeFavorites } from './chart-favorites';
import { ChartNavBadge, ChartNavGroup, ChartSectionNavComponent } from './chart-section-nav.component';
import { OverviewTabComponent } from './tabs/overview-tab.component';
import { EncountersTabComponent } from './tabs/encounters-tab.component';
import { ProblemsTabComponent } from './tabs/problems-tab.component';
import { DiagnosesTabComponent } from './tabs/diagnoses-tab.component';
import { MedicalHistoryTabComponent } from './tabs/medical-history-tab.component';
import { TimelineTabComponent } from './tabs/timeline-tab.component';
import { AnatomicalMapTabComponent } from './tabs/anatomical-map-tab.component';
import { ClinicalNotesTabComponent } from './tabs/clinical-notes-tab.component';
import { AllergiesTabComponent } from './tabs/allergies-tab.component';
import { VitalsTabComponent } from './tabs/vitals-tab.component';
import { GrowthTabComponent } from './tabs/growth-tab.component';
import { AssessmentsTabComponent } from './tabs/assessments-tab.component';
import { OrdersTabComponent } from './tabs/orders-tab.component';
import { LabResultsTabComponent } from './tabs/lab-results-tab.component';
import { ImagingTabComponent } from './tabs/imaging-tab.component';
import { PathologyTabComponent } from './tabs/pathology-tab.component';
import { MedicationsTabComponent } from './tabs/medications-tab.component';
import { MedicationReconciliationTabComponent } from './tabs/medication-reconciliation-tab.component';
import { CarePlansTabComponent } from './tabs/care-plans-tab.component';
import { IntakeOutputTabComponent } from './tabs/intake-output-tab.component';
import { WoundAssessmentsTabComponent } from './tabs/wound-assessments-tab.component';
import { ReferralsTabComponent } from './tabs/referrals-tab.component';
import { ConsultationsTabComponent } from './tabs/consultations-tab.component';
import { DocumentsTabComponent } from './tabs/documents-tab.component';
import { PregnancyTabComponent } from './tabs/pregnancy-tab.component';
import { AlertsTabComponent } from './tabs/alerts-tab.component';
import { FhirExportTabComponent } from './tabs/fhir-export-tab.component';
import { AdmissionsTabComponent } from './tabs/admissions-tab.component';
import { MarTabComponent } from './tabs/mar-tab.component';
import { ProceduresTabComponent } from './tabs/procedures-tab.component';
import { ImmunizationsTabComponent } from './tabs/immunizations-tab.component';
import { DevicesTabComponent } from './tabs/devices-tab.component';
import { ConsentsTabComponent } from './tabs/consents-tab.component';
import { FollowUpsTabComponent } from './tabs/follow-ups-tab.component';
import { AppointmentsTabComponent } from './tabs/appointments-tab.component';
import { BillingTabComponent } from './tabs/billing-tab.component';
import { HandoversTabComponent } from './tabs/handovers-tab.component';
import { NursingTasksTabComponent } from './tabs/nursing-tasks-tab.component';
import { OutcomeMeasuresTabComponent } from './tabs/outcome-measures-tab.component';
import { PhysioAssessmentTabComponent } from './tabs/physio-assessment-tab.component';
import { DischargeTabComponent } from './tabs/discharge-tab.component';
import { TriageTabComponent } from './tabs/triage-tab.component';
import { SurgeryTabComponent } from './tabs/surgery-tab.component';
import { AccessLogTabComponent } from './tabs/access-log-tab.component';
import { CorrectionsTabComponent } from './tabs/corrections-tab.component';
import { EmrEnumPipe } from '../shared/enum-label';
import { EmrWhenPipe } from '../shared/local-time';

/**
 * The patient chart -- the clinician's workspace. The banner and its clinical context load first
 * and stay pinned; each clinical area loads its own data only once its tab is opened, so opening a
 * chart never pulls the patient's whole lifetime record (Master EMR Spec §8, §89).
 */
@Component({
  selector: 'his-emr-patient-chart-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, 
    TranslatePipe,
    AppShellLayoutComponent,
    PrintableDocumentComponent,
    EmrNavComponent,
    PatientHeaderComponent,
    ChartSectionNavComponent,
    OverviewTabComponent,
    EncountersTabComponent,
    ProblemsTabComponent,
    DiagnosesTabComponent,
    MedicalHistoryTabComponent,
    TimelineTabComponent,
    AnatomicalMapTabComponent,
    ClinicalNotesTabComponent,
    AllergiesTabComponent,
    VitalsTabComponent,
    GrowthTabComponent,
    AssessmentsTabComponent,
    OrdersTabComponent,
    LabResultsTabComponent,
    ImagingTabComponent,
    PathologyTabComponent,
    MedicationsTabComponent,
    MedicationReconciliationTabComponent,
    CarePlansTabComponent,
    IntakeOutputTabComponent,
    WoundAssessmentsTabComponent,
    ReferralsTabComponent,
    ConsultationsTabComponent,
    DocumentsTabComponent,
    PregnancyTabComponent,
    AlertsTabComponent,
    FhirExportTabComponent,
    AdmissionsTabComponent,
    MarTabComponent,
    ProceduresTabComponent,
    SurgeryTabComponent,
    ImmunizationsTabComponent,
    DevicesTabComponent,
    ConsentsTabComponent,
    AccessLogTabComponent,
    CorrectionsTabComponent,
    FollowUpsTabComponent,
    AppointmentsTabComponent,
    BillingTabComponent,
    HandoversTabComponent,
    NursingTasksTabComponent,
    OutcomeMeasuresTabComponent,
    PhysioAssessmentTabComponent,
    DischargeTabComponent,
    TriageTabComponent,
  ],
  styleUrl: './patient-chart.page.scss',
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav class="no-print">
        <his-emr-nav />
      </div>

      <div class="patient-chart">
        <!-- The banner stays pinned under the site header, so patient identity is never off screen
             (spec §7, §85); its height feeds the section menu's own pinned offset. -->
        <div #chartHeader class="patient-chart__sticky no-print">
          <his-emr-patient-header
            [patient]="patient()"
            [context]="chartContext()"
            [loadingContext]="loadingContext()"
            [printing]="preparingSummary()"
            (openTab)="openTab($event)"
            (print)="printSummary()"
          />
        </div>

        @if (patient(); as p) {
          <div class="print-only">
            <gl-printable-document
              [title]="'emr.s.patientSummary' | translate"
              [subtitle]="fullName(p) + ' — MRN ' + p.mrn"
            >
              <dl class="patient-chart__print-meta">
                <dt>{{ 'emr.s.dateOfBirth' | translate }}</dt>
                <dd>
                  {{ p.dateOfBirth }} ({{
                    'emr.s.ageYearsShort'
                      | translate: { age: calculateAge(p.dateOfBirth) }
                  }})
                </dd>
                <dt>{{ 'emr.s.sex' | translate }}</dt>
                <dd>{{ p.biologicalSex | emrEnum }}</dd>
                <dt>{{ 'emr.s.bloodType' | translate }}</dt>
                <dd>{{ p.bloodType | emrEnum }}</dd>
                <dt>{{ 'emr.s.phone' | translate }}</dt>
                <dd>{{ p.phoneNumber || '—' }}</dd>
              </dl>

              <h2>{{ 'emr.s.allergies' | translate }}</h2>
              @if (summaryAllergies().length === 0) {
                <p>{{ 'emr.s.noKnownAllergiesRecorded' | translate }}</p>
              } @else {
                <ul>
                  @for (allergy of summaryAllergies(); track allergy.id) {
                    <li>
                      {{ allergy.allergen }} —
                      {{ allergy.reactionDescription }} ({{ allergy.severity | emrEnum }})
                    </li>
                  }
                </ul>
              }

              <h2>{{ 'emr.s.activeProblems' | translate }}</h2>
              @if (summaryProblems().length === 0) {
                <p>{{ 'emr.s.noActiveProblemsRecorded' | translate }}</p>
              } @else {
                <ul>
                  @for (problem of summaryProblems(); track problem.id) {
                    <li>
                      {{ problem.description }} ({{ problem.chronicity | emrEnum }})
                    </li>
                  }
                </ul>
              }

              <h2>{{ 'emr.s.activeMedications' | translate }}</h2>
              @if (summaryMedications().length === 0) {
                <p>{{ 'emr.s.noActiveMedications' | translate }}</p>
              } @else {
                <ul>
                  @for (
                    medication of summaryMedications();
                    track medication.id
                  ) {
                    <li>
                      {{ medication.medicationName }} — {{ medication.dose }},
                      {{ medication.route | emrEnum }}, {{ medication.frequency }}
                    </li>
                  }
                </ul>
              }

              <h2>{{ 'emr.s.latestVitalSigns' | translate }}</h2>
              @if (summaryVitals(); as vitals) {
                <ul>
                  @if (vitals.systolicBloodPressure !== null) {
                    <li>
                      {{
                        'emr.s.bloodPressureReading'
                          | translate
                            : {
                                systolic: vitals.systolicBloodPressure,
                                diastolic: vitals.diastolicBloodPressure,
                              }
                      }}
                    </li>
                  }
                  @if (vitals.heartRate !== null) {
                    <li>
                      {{
                        'emr.s.heartRateReading'
                          | translate: { value: vitals.heartRate }
                      }}
                    </li>
                  }
                  @if (vitals.temperatureCelsius !== null) {
                    <li>
                      {{
                        'emr.s.temperatureReading'
                          | translate: { value: vitals.temperatureCelsius }
                      }}
                    </li>
                  }
                  @if (vitals.respiratoryRate !== null) {
                    <li>
                      {{
                        'emr.s.respiratoryRateReading'
                          | translate: { value: vitals.respiratoryRate }
                      }}
                    </li>
                  }
                  @if (vitals.oxygenSaturation !== null) {
                    <li>
                      {{
                        'emr.s.spo2Reading'
                          | translate: { value: vitals.oxygenSaturation }
                      }}
                    </li>
                  }
                  <li>
                    {{
                      'emr.s.recordedAtTime'
                        | translate: { time: (vitals.recordedAt | emrWhen) }
                    }}
                  </li>
                </ul>
              } @else {
                <p>{{ 'emr.s.noVitalSignsRecorded' | translate }}</p>
              }
            </gl-printable-document>
          </div>
        }

        @if (patientId; as id) {
          <div class="patient-chart__body no-print">
          <his-emr-chart-section-nav
            class="patient-chart__nav"
            [groups]="groups()"
            [activeTab]="activeTab()"
            [favorites]="favorites()"
            [favoritesTitle]="favoritesTitle()"
            [badges]="badges()"
            (openTab)="openTab($event)"
            (toggleFavorite)="toggleFavorite($event)"
          />
          <div class="patient-chart__content">
            @switch (activeTab()) {
              @case ('overview') {
                <his-emr-overview-tab
                  [patientId]="id"
                  [context]="chartContext()"
                  (openTab)="openTab($event)"
                />
              }
              @case ('encounters') {
                <his-emr-encounters-tab [patientId]="id" (openTab)="openTab($event)" />
              }
              @case ('problems') {
                <his-emr-problems-tab [patientId]="id" />
              }
              @case ('diagnoses') {
                <his-emr-diagnoses-tab [patientId]="id" />
              }
              @case ('history') {
                <his-emr-medical-history-tab [patientId]="id" />
              }
              @case ('timeline') {
                <his-emr-timeline-tab
                  [patientId]="id"
                  (openTab)="openTab($event)"
                />
              }
              @case ('anatomicalMap') {
                <his-emr-anatomical-map-tab [patientId]="id" />
              }
              @case ('clinicalNotes') {
                <his-emr-clinical-notes-tab [patientId]="id" />
              }
              @case ('allergies') {
                <his-emr-allergies-tab
                  [patientId]="id"
                  (allergiesChanged)="reloadContext()"
                />
              }
              @case ('vitals') {
                <his-emr-vitals-tab [patientId]="id" />
              }
              @case ('growth') {
                <his-emr-growth-tab [patientId]="id" />
              }
              @case ('assessments') {
                <his-emr-assessments-tab [patientId]="id" />
              }
              @case ('orders') {
                <his-emr-orders-tab [patientId]="id" />
              }
              @case ('labResults') {
                <his-emr-lab-results-tab [patientId]="id" />
              }
              @case ('imaging') {
                <his-emr-imaging-tab [patientId]="id" />
              }
              @case ('pathology') {
                <his-emr-pathology-tab [patientId]="id" />
              }
              @case ('medications') {
                <his-emr-medications-tab [patientId]="id" />
              }
              @case ('medicationReconciliation') {
                <his-emr-medication-reconciliation-tab [patientId]="id" />
              }
              @case ('carePlans') {
                <his-emr-care-plans-tab [patientId]="id" (openTab)="openTab($event)" />
              }
              @case ('intakeOutput') {
                <his-emr-intake-output-tab [patientId]="id" />
              }
              @case ('woundAssessments') {
                <his-emr-wound-assessments-tab [patientId]="id" />
              }
              @case ('referrals') {
                <his-emr-referrals-tab [patientId]="id" />
              }
              @case ('consultations') {
                <his-emr-consultations-tab [patientId]="id" />
              }
              @case ('documents') {
                <his-emr-documents-tab [patientId]="id" />
              }
              @case ('pregnancy') {
                <his-emr-pregnancy-tab [patientId]="id" />
              }
              @case ('alerts') {
                <his-emr-alerts-tab [patientId]="id" />
              }
              @case ('admissions') {
                <his-emr-admissions-tab [patientId]="id" />
              }
              @case ('mar') {
                <his-emr-mar-tab
                  [patientId]="id"
                  [patientLabel]="patientLabel()"
                  [patientMrn]="patient()?.mrn ?? ''"
                />
              }
              @case ('procedures') {
                <his-emr-procedures-tab [patientId]="id" />
              }
              @case ('surgery') {
                <his-emr-surgery-tab
                  [patientId]="id"
                  [patientMrnValue]="patient()?.mrn ?? ''"
                  [patientLabelValue]="patientLabel()"
                />
              }
              @case ('immunizations') {
                <his-emr-immunizations-tab [patientId]="id" />
              }
              @case ('devices') {
                <his-emr-devices-tab [patientId]="id" />
              }
              @case ('consents') {
                <his-emr-consents-tab [patientId]="id" />
              }
              @case ('corrections') {
                <his-emr-corrections-tab [patientId]="id" />
              }
              @case ('accessLog') {
                <his-emr-access-log-tab [patientId]="id" />
              }
              @case ('followUps') {
                <his-emr-follow-ups-tab [patientId]="id" (openTab)="openTab($event)" />
              }
              @case ('appointments') {
                <his-emr-appointments-tab [patientId]="id" />
              }
              @case ('billing') {
                <his-emr-billing-tab [patientId]="id" />
              }
              @case ('nursingTasks') {
                <his-emr-nursing-tasks-tab [patientId]="id" />
              }
              @case ('physioAssessment') {
                <his-emr-physio-assessment-tab [patientId]="id" (openTab)="openTab($event)" />
              }
              @case ('outcomeMeasures') {
                <his-emr-outcome-measures-tab [patientId]="id" />
              }
              @case ('handovers') {
                <his-emr-handovers-tab [patientId]="id" />
              }
              @case ('discharge') {
                <his-emr-discharge-tab [patientId]="id" />
              }
              @case ('triage') {
                <his-emr-triage-tab [patientId]="id" />
              }
              @case ('fhirExport') {
                <his-emr-fhir-export-tab [patientId]="id" />
              }
            }
          </div>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class PatientChartPage {
  private readonly patientService = inject(PatientService);
  private readonly allergyService = inject(AllergyService);
  private readonly problemService = inject(ProblemService);
  private readonly medicationOrderService = inject(MedicationOrderService);
  private readonly vitalSignsService = inject(VitalSignsService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly permissionService = inject(PermissionService);

  private readonly authService = inject(AuthService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly patient = signal<Patient | null>(null);
  protected readonly chartContext = signal<PatientChartContext | null>(null);
  protected readonly loadingContext = signal(true);
  protected readonly activeTab = signal<ChartTab>('overview');
  protected readonly preparingSummary = signal(false);
  protected readonly summaryAllergies = signal<Allergy[]>([]);
  protected readonly summaryProblems = signal<Problem[]>([]);
  protected readonly summaryMedications = signal<MedicationOrder[]>([]);
  protected readonly summaryVitals = signal<VitalSigns | null>(null);

  protected readonly fullName = fullName;
  protected readonly calculateAge = calculateAge;

  private readonly chartHeader = viewChild<ElementRef<HTMLElement>>('chartHeader');
  private readonly translate = inject(TranslateService);

  /**
   * Every area the signed-in user may read, grouped. Areas the user cannot read are removed, not
   * merely disabled (spec §33); nothing else is ever hidden -- the department's favourites lead
   * instead (chart-favorites.ts).
   */
  protected readonly groups = computed<ChartNavGroup[]>(() => {
    this.translate.currentLang();

    return CHART_GROUPS.map((group) => ({
      key: group.key,
      icon: group.icon,
      label: translateLabel(this.translate, 'emr.tab', group.label),
      tabs: group.tabs
        .filter((tab) => this.permissionService.hasPermission(tab.permission))
        .filter((tab) => tabAppliesToSex(tab, this.patient()?.biologicalSex ?? null))
        .map((tab) => ({
          key: tab.key,
          englishLabel: tab.label,
          label: translateLabel(this.translate, 'emr.tab', tab.label),
        })),
    })).filter((group) => group.tabs.length > 0);
  });

  /** The department of the visit the patient is in now; it picks the default favourites. */
  private readonly department = computed(() => this.chartContext()?.currentEncounter ?? null);

  private readonly favoritesKey = computed(() =>
    favoritesStorageKey(this.authService.currentUser()?.userId, this.department()?.departmentCode),
  );

  /** Stars changed in this session, by storage key, so the list updates without re-reading storage. */
  private readonly changedFavorites = signal<Record<string, ChartTab[]>>({});

  private readonly ownFavorites = computed(() => {
    const key = this.favoritesKey();
    return (
      this.changedFavorites()[key] ??
      readFavorites(key, isChartTab) ??
      defaultFavoritesFor(this.department()?.departmentCode)
    );
  });

  protected readonly favorites = computed(() => {
    const readable = new Set(this.groups().flatMap((group) => group.tabs.map((tab) => tab.key)));
    return this.ownFavorites().filter((tab) => readable.has(tab));
  });

  protected readonly favoritesTitle = computed(() => {
    this.translate.currentLang();
    const encounter = this.department();
    const name = encounter
      ? (this.translate.currentLang() === 'ar' ? encounter.departmentNameAr : encounter.departmentNameEn) ??
        encounter.departmentNameEn
      : null;

    return name
      ? this.translate.instant('emr.chart.departmentFavorites', { department: name })
      : this.translate.instant('emr.chart.myFavorites');
  });

  /** Counts the banner's chart context already carries; the ones that need acting on are flagged. */
  protected readonly badges = computed<Partial<Record<ChartTab, ChartNavBadge>>>(() => {
    const ctx = this.chartContext();
    if (!ctx) {
      return {};
    }

    const badges: Partial<Record<ChartTab, ChartNavBadge>> = {};
    if (ctx.activeAllergies.length > 0) {
      badges.allergies = { count: ctx.activeAllergies.length, attention: false };
    }
    if (ctx.activeAlertCount > 0) {
      badges.alerts = { count: ctx.activeAlertCount, attention: ctx.criticalAlertCount > 0 };
    }
    if (ctx.unacknowledgedCriticalResultCount > 0) {
      badges.labResults = { count: ctx.unacknowledgedCriticalResultCount, attention: true };
    }
    return badges;
  });

  protected readonly patientLabel = computed(() => {
    const patient = this.patient();
    return patient
      ? `${fullName(patient)} (MRN ${patient.mrn})`
      : this.translate.instant('emr.s.thisPatient');
  });

  protected readonly patientId = this.route.snapshot.paramMap.get('id');

  constructor() {
    const destroyRef = inject(DestroyRef);

    // The section menu pins itself just under the banner, whose height changes as chips come and go.
    afterNextRender(() => {
      const header = this.chartHeader()?.nativeElement;
      if (!header || typeof ResizeObserver === 'undefined') {
        return;
      }

      const observer = new ResizeObserver(() =>
        this.host.nativeElement.style.setProperty('--chart-header-height', `${header.offsetHeight}px`),
      );
      observer.observe(header);
      destroyRef.onDestroy(() => observer.disconnect());
    });

    if (this.patientId) {
      this.patientService
        .getById(this.patientId)
        .subscribe((patient) => this.patient.set(patient));
      this.reloadContext();
    }

    const requestedTab = this.route.snapshot.queryParamMap.get('tab');
    const visible = this.groups();

    if (
      isChartTab(requestedTab) &&
      visible.some((group) =>
        group.tabs.some((tab) => tab.key === requestedTab),
      )
    ) {
      this.activeTab.set(requestedTab);
    } else if (
      visible.length > 0 &&
      !visible.some((group) => group.tabs.some((tab) => tab.key === 'overview'))
    ) {
      this.activeTab.set(visible[0].tabs[0].key);
    }
  }

  protected toggleFavorite(tab: ChartTab): void {
    const current = this.ownFavorites();
    const next = current.includes(tab) ? current.filter((key) => key !== tab) : [...current, tab];
    const key = this.favoritesKey();

    writeFavorites(key, next);
    this.changedFavorites.update((changed) => ({ ...changed, [key]: next }));
  }

  protected reloadContext(): void {
    if (!this.patientId) {
      return;
    }

    this.loadingContext.set(true);

    this.patientService.getChartContext(this.patientId).subscribe({
      next: (context) => {
        this.chartContext.set(context);
        this.loadingContext.set(false);
      },
      error: () => {
        this.chartContext.set(null);
        this.loadingContext.set(false);
      },
    });
  }

  // Keeps the active tab in the URL so a refresh or a shared link lands on the same section.
  protected openTab(tab: string): void {
    if (
      !isChartTab(tab) ||
      !this.groups().some((group) =>
        group.tabs.some((candidate) => candidate.key === tab),
      )
    ) {
      return;
    }

    this.activeTab.set(tab);
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { tab },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  protected printSummary(): void {
    if (!this.patientId) {
      return;
    }

    this.preparingSummary.set(true);

    forkJoin({
      allergies: this.allergyService.listForPatient(this.patientId, 'Active'),
      problems: this.problemService.listForPatient(this.patientId, 'Active'),
      medications: this.medicationOrderService.listForPatient(
        this.patientId,
        null,
        50,
        'Active',
      ),
      vitals: this.vitalSignsService.getLatestForPatient(this.patientId),
    }).subscribe({
      next: ({ allergies, problems, medications, vitals }) => {
        this.summaryAllergies.set(allergies);
        this.summaryProblems.set(problems);
        this.summaryMedications.set([...medications.items]);
        this.summaryVitals.set(vitals);
        this.preparingSummary.set(false);
        setTimeout(() => window.print(), 100);
      },
      error: () => {
        this.toastService.error(
          this.translate.instant('emr.s.failedToPrepareThePatientSummary'),
        );
        this.preparingSummary.set(false);
      },
    });
  }
}
