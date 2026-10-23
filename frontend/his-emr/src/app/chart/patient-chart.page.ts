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
import {
  CHART_GROUPS,
  ChartTab,
  groupForTab,
  isChartTab,
  tabAppliesToSex,
} from './chart-navigation';
import { clinicalAreaProfileFor } from './clinical-area-profile';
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
        <!-- The full card scrolls away; only the navigation stays pinned, under the site header. -->
        <div #headerCard class="no-print">
          <his-emr-patient-header
            [patient]="patient()"
            [context]="chartContext()"
            [loadingContext]="loadingContext()"
            [printing]="preparingSummary()"
            (openTab)="openTab($event)"
            (print)="printSummary()"
          />
        </div>

        <div class="patient-chart__sticky no-print">
          <!-- Patient identity is never off screen (spec §7, §85): once the card has scrolled away,
               a one-line strip keeps the name, MRN and allergies above the tabs. -->
          @if (headerHidden() && patient(); as p) {
            <div class="pstrip" role="status">
              <span class="pstrip__avatar" aria-hidden="true">{{ initials(p) }}</span>
              <strong class="pstrip__name">{{ fullName(p) }}</strong>
              <span class="pstrip__mrn">{{ p.mrn }}</span>
              @for (allergy of stripAllergies(); track allergy.id) {
                <span class="pstrip__allergy">
                  <i class="pi pi-exclamation-triangle" aria-hidden="true"></i>{{ allergy.allergen }}
                </span>
              }
            </div>
          }

          <nav class="ptabs" [attr.aria-label]="'emr.s.chartAreas' | translate">
            <div class="ptabs__groups" role="tablist">
              @for (group of groups(); track group.key) {
                <button
                  type="button"
                  role="tab"
                  class="ptabs__group"
                  [class.ptabs__group--active]="group.key === activeGroup()"
                  [attr.aria-selected]="group.key === activeGroup()"
                  (click)="openGroup(group.key)"
                >
                  <i class="pi {{ group.icon }}" aria-hidden="true"></i>
                  {{ group.label }}
                </button>
              }
            </div>
          </nav>

          @if (visibleTabs().length > 1 || clinicalArea()) {
            <div class="ptabs__sub">
              @if (visibleTabs().length > 1) {
                <nav class="ptabs__tabs" [attr.aria-label]="'emr.s.chartSections' | translate">
                  @for (tab of visibleTabs(); track tab.key) {
                    <button
                      type="button"
                      class="ptabs__tab"
                      [class.ptabs__tab--active]="tab.key === activeTab()"
                      [attr.aria-current]="
                        tab.key === activeTab() ? 'page' : null
                      "
                      (click)="openTab(tab.key)"
                    >
                      {{ tab.label }}
                    </button>
                  }
                </nav>
              }
              @if (clinicalArea(); as area) {
                <button
                  type="button"
                  class="chart-area"
                  [class.chart-area--all]="showAllAreas()"
                  [attr.aria-pressed]="!showAllAreas()"
                  (click)="showAllAreas.set(!showAllAreas())"
                >
                  <span class="chart-area__name">{{
                    clinicalAreaLabel()
                  }}</span>
                  @if (showAllAreas()) {
                    <span class="chart-area__hint">{{
                      'emr.s.focusOnArea' | translate
                    }}</span>
                  } @else if (hiddenTabCount() > 0) {
                    <span class="chart-area__hint">{{
                      'emr.s.showAllAreas'
                        | translate: { count: hiddenTabCount() }
                    }}</span>
                  }
                </button>
              }
            </div>
          }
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
          <div class="patient-chart__content no-print">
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

  protected readonly patient = signal<Patient | null>(null);
  protected readonly chartContext = signal<PatientChartContext | null>(null);
  protected readonly loadingContext = signal(true);
  protected readonly activeTab = signal<ChartTab>('overview');
  protected readonly activeGroup = signal<string>('summary');
  protected readonly preparingSummary = signal(false);
  protected readonly summaryAllergies = signal<Allergy[]>([]);
  protected readonly summaryProblems = signal<Problem[]>([]);
  protected readonly summaryMedications = signal<MedicationOrder[]>([]);
  protected readonly summaryVitals = signal<VitalSigns | null>(null);

  protected readonly fullName = fullName;

  private readonly headerCard = viewChild<ElementRef<HTMLElement>>('headerCard');
  /** True once the patient card has scrolled up under the pinned bar. */
  protected readonly headerHidden = signal(false);
  protected readonly stripAllergies = computed(() => this.chartContext()?.activeAllergies ?? []);

  protected initials(patient: Patient): string {
    return `${patient.firstName.charAt(0)}${patient.lastName.charAt(0)}`.toUpperCase();
  }
  protected readonly calculateAge = calculateAge;

  private readonly translate = inject(TranslateService);

  /**
   * The clinical area of the encounter the patient is currently in, which decides how much of the
   * chart is shown by default. Null means "no open encounter, no department on it, or a department
   * with no profile" -- in all three the whole chart is shown.
   */
  protected readonly clinicalArea = computed(() =>
    clinicalAreaProfileFor(
      this.chartContext()?.currentEncounter?.departmentCode,
    ),
  );

  /** Set by the clinician to see every area regardless of the department they are working in. */
  protected readonly showAllAreas = signal(false);

  /**
   * Every tab the user is allowed to see here, before the clinical area narrows it down. Kept
   * separate so the header can say how much the area profile is folding away.
   */
  private readonly permittedGroups = computed(() => {
    this.translate.currentLang();

    return CHART_GROUPS.map((group) => ({
      ...group,
      label: translateLabel(this.translate, 'emr.tab', group.label),
      tabs: group.tabs
        .filter((tab) => this.permissionService.hasPermission(tab.permission))
        .filter((tab) =>
          tabAppliesToSex(tab, this.patient()?.biologicalSex ?? null),
        )
        .map((tab) => ({
          ...tab,
          label: translateLabel(this.translate, 'emr.tab', tab.label),
        })),
    })).filter((group) => group.tabs.length > 0);
  });

  /** Clinical areas the signed-in user cannot read are removed, not merely disabled (spec §33). */
  protected readonly groups = computed(() => {
    const permitted = this.permittedGroups();
    const area = this.clinicalArea();

    if (area === null || this.showAllAreas()) {
      return permitted;
    }

    // The tab being read never disappears from under the clinician, even when the profile would
    // not have led with it -- they navigated there deliberately.
    const activeTab = this.activeTab();

    return permitted
      .map((group) => ({
        ...group,
        tabs: group.tabs.filter(
          (tab) => area.tabs.has(tab.key) || tab.key === activeTab,
        ),
      }))
      .filter((group) => group.tabs.length > 0);
  });

  /** The department name in the reading language, for the chip that says what the chart is showing. */
  protected readonly clinicalAreaLabel = computed(() => {
    const encounter = this.chartContext()?.currentEncounter;

    if (!encounter) {
      return '';
    }

    return (
      (this.translate.currentLang() === 'ar'
        ? encounter.departmentNameAr
        : encounter.departmentNameEn) ??
      encounter.departmentNameEn ??
      encounter.departmentCode ??
      ''
    );
  });

  /** How many areas the department profile is currently folding away, for the header to declare. */
  protected readonly hiddenTabCount = computed(() => {
    const countTabs = (groups: readonly { tabs: readonly unknown[] }[]) =>
      groups.reduce((total, group) => total + group.tabs.length, 0);

    return countTabs(this.permittedGroups()) - countTabs(this.groups());
  });

  protected readonly patientLabel = computed(() => {
    const patient = this.patient();
    return patient
      ? `${fullName(patient)} (MRN ${patient.mrn})`
      : this.translate.instant('emr.s.thisPatient');
  });

  protected readonly visibleTabs = computed(
    () =>
      this.groups().find((group) => group.key === this.activeGroup())?.tabs ??
      [],
  );

  protected readonly patientId = this.route.snapshot.paramMap.get('id');

  constructor() {
    const destroyRef = inject(DestroyRef);

    // The site header is 70px tall; the card counts as gone once it is entirely beneath it.
    afterNextRender(() => {
      const card = this.headerCard()?.nativeElement;
      if (!card || typeof IntersectionObserver === 'undefined') {
        return;
      }

      const observer = new IntersectionObserver(
        ([entry]) => this.headerHidden.set(!entry.isIntersecting),
        { rootMargin: '-70px 0px 0px 0px' },
      );
      observer.observe(card);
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
      this.activeGroup.set(groupForTab(requestedTab));
    } else if (
      visible.length > 0 &&
      !visible.some((group) => group.tabs.some((tab) => tab.key === 'overview'))
    ) {
      this.activeTab.set(visible[0].tabs[0].key);
      this.activeGroup.set(visible[0].key);
    }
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

  /** Selecting a group opens its first tab, so the group bar is never a dead end. */
  protected openGroup(groupKey: string): void {
    const group = this.groups().find((candidate) => candidate.key === groupKey);

    if (!group) {
      return;
    }

    this.activeGroup.set(groupKey);

    if (!group.tabs.some((tab) => tab.key === this.activeTab())) {
      this.openTab(group.tabs[0].key);
    }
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
    this.activeGroup.set(groupForTab(tab));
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
