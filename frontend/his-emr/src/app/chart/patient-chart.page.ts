import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin } from 'rxjs';
import { TabsModule } from 'primeng/tabs';
import { AppShellLayoutComponent, ButtonComponent, PrintableDocumentComponent, ToastService } from '@greenland/his-shared';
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
import { DischargeTabComponent } from './tabs/discharge-tab.component';
import { TriageTabComponent } from './tabs/triage-tab.component';

type ChartTab =
  | 'overview'
  | 'timeline'
  | 'encounters'
  | 'problems'
  | 'diagnoses'
  | 'history'
  | 'anatomicalMap'
  | 'clinicalNotes'
  | 'allergies'
  | 'vitals'
  | 'assessments'
  | 'orders'
  | 'labResults'
  | 'imaging'
  | 'pathology'
  | 'medications'
  | 'medicationReconciliation'
  | 'carePlans'
  | 'intakeOutput'
  | 'woundAssessments'
  | 'referrals'
  | 'consultations'
  | 'documents'
  | 'pregnancy'
  | 'alerts'
  | 'admissions'
  | 'mar'
  | 'procedures'
  | 'immunizations'
  | 'devices'
  | 'consents'
  | 'followUps'
  | 'discharge'
  | 'triage'
  | 'fhirExport';

/**
 * The Patient Clinical Chart -- the clinician's main workspace (Master EMR Spec §6). Each tab
 * loads its own data lazily on first activation rather than the chart loading everything up
 * front (spec §8/§98 -- do not query the entire patient history in one request).
 */
@Component({
  selector: 'his-emr-patient-chart-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    PrintableDocumentComponent,
    SlicePipe,
    TabsModule,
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
    ImmunizationsTabComponent,
    DevicesTabComponent,
    ConsentsTabComponent,
    FollowUpsTabComponent,
    DischargeTabComponent,
    TriageTabComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav class="no-print">
        <his-emr-nav />
      </div>

      <div class="patient-chart">
        <div class="no-print">
          <his-emr-patient-header [patient]="patient()" />
        </div>

        <div class="patient-chart__toolbar no-print">
          <gl-button variant="secondary" [loading]="preparingSummary()" (pressed)="printSummary()">Print Summary</gl-button>
        </div>

        @if (patient(); as p) {
          <div class="print-only">
            <gl-printable-document title="Patient Summary" [subtitle]="fullName(p) + ' — MRN ' + p.mrn">
              <dl class="patient-chart__print-meta">
                <dt>Date of Birth</dt>
                <dd>{{ p.dateOfBirth }} ({{ calculateAge(p.dateOfBirth) }}y)</dd>
                <dt>Sex</dt>
                <dd>{{ p.biologicalSex }}</dd>
                <dt>Blood Type</dt>
                <dd>{{ p.bloodType }}</dd>
                <dt>Phone</dt>
                <dd>{{ p.phoneNumber || '—' }}</dd>
              </dl>

              <h2>Allergies</h2>
              @if (summaryAllergies().length === 0) {
                <p>No known allergies recorded.</p>
              } @else {
                <ul>
                  @for (allergy of summaryAllergies(); track allergy.id) {
                    <li>{{ allergy.allergen }} — {{ allergy.reactionDescription }} ({{ allergy.severity }})</li>
                  }
                </ul>
              }

              <h2>Active Problems</h2>
              @if (summaryProblems().length === 0) {
                <p>No active problems recorded.</p>
              } @else {
                <ul>
                  @for (problem of summaryProblems(); track problem.id) {
                    <li>{{ problem.description }} ({{ problem.chronicity }})</li>
                  }
                </ul>
              }

              <h2>Active Medications</h2>
              @if (summaryMedications().length === 0) {
                <p>No active medications.</p>
              } @else {
                <ul>
                  @for (medication of summaryMedications(); track medication.id) {
                    <li>{{ medication.medicationName }} — {{ medication.dose }}, {{ medication.route }}, {{ medication.frequency }}</li>
                  }
                </ul>
              }

              <h2>Latest Vital Signs</h2>
              @if (summaryVitals(); as vitals) {
                <ul>
                  @if (vitals.systolicBloodPressure !== null) {
                    <li>Blood Pressure: {{ vitals.systolicBloodPressure }}/{{ vitals.diastolicBloodPressure }} mmHg</li>
                  }
                  @if (vitals.heartRate !== null) {
                    <li>Heart Rate: {{ vitals.heartRate }} bpm</li>
                  }
                  @if (vitals.temperatureCelsius !== null) {
                    <li>Temperature: {{ vitals.temperatureCelsius }} °C</li>
                  }
                  @if (vitals.respiratoryRate !== null) {
                    <li>Respiratory Rate: {{ vitals.respiratoryRate }} /min</li>
                  }
                  @if (vitals.oxygenSaturation !== null) {
                    <li>SpO2: {{ vitals.oxygenSaturation }}%</li>
                  }
                  <li>Recorded: {{ vitals.recordedAt | slice: 0 : 16 }}</li>
                </ul>
              } @else {
                <p>No vital signs recorded.</p>
              }
            </gl-printable-document>
          </div>
        }

        @if (patientId; as id) {
          <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="patient-chart__tabs no-print">
            <p-tablist>
              @for (tab of tabs; track tab.key) {
                <p-tab [value]="tab.key">{{ tab.label }}</p-tab>
              }
            </p-tablist>
          </p-tabs>

          <div class="patient-chart__content no-print">
            @switch (activeTab()) {
              @case ('overview') {
                <his-emr-overview-tab [patientId]="id" (openTab)="openTab($event)" />
              }
              @case ('encounters') {
                <his-emr-encounters-tab [patientId]="id" />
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
                <his-emr-timeline-tab [patientId]="id" />
              }
              @case ('anatomicalMap') {
                <his-emr-anatomical-map-tab [patientId]="id" />
              }
              @case ('clinicalNotes') {
                <his-emr-clinical-notes-tab [patientId]="id" />
              }
              @case ('allergies') {
                <his-emr-allergies-tab [patientId]="id" />
              }
              @case ('vitals') {
                <his-emr-vitals-tab [patientId]="id" />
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
                <his-emr-care-plans-tab [patientId]="id" />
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
                <his-emr-mar-tab [patientId]="id" />
              }
              @case ('procedures') {
                <his-emr-procedures-tab [patientId]="id" />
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
              @case ('followUps') {
                <his-emr-follow-ups-tab [patientId]="id" />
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

  protected readonly patient = signal<Patient | null>(null);
  protected readonly activeTab = signal<ChartTab>('overview');
  protected readonly preparingSummary = signal(false);
  protected readonly summaryAllergies = signal<Allergy[]>([]);
  protected readonly summaryProblems = signal<Problem[]>([]);
  protected readonly summaryMedications = signal<MedicationOrder[]>([]);
  protected readonly summaryVitals = signal<VitalSigns | null>(null);

  protected readonly fullName = fullName;
  protected readonly calculateAge = calculateAge;

  protected printSummary(): void {
    if (!this.patientId) {
      return;
    }

    this.preparingSummary.set(true);

    forkJoin({
      allergies: this.allergyService.listForPatient(this.patientId, 'Active'),
      problems: this.problemService.listForPatient(this.patientId, 'Active'),
      medications: this.medicationOrderService.listForPatient(this.patientId, null, 50, 'Active'),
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
        this.toastService.error('Failed to prepare the patient summary.');
        this.preparingSummary.set(false);
      },
    });
  }

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.openTab(value as ChartTab);
    }
  }

  // Keeps the active tab in the URL so a refresh or shared link lands on the same tab.
  protected openTab(tab: string): void {
    if (!this.tabs.some((candidate) => candidate.key === tab)) {
      return;
    }

    this.activeTab.set(tab as ChartTab);
    this.router.navigate([], { relativeTo: this.route, queryParams: { tab }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  protected readonly tabs: { key: ChartTab; label: string }[] = [
    { key: 'overview', label: 'Overview' },
    { key: 'encounters', label: 'Encounters' },
    { key: 'triage', label: 'Triage' },
    { key: 'admissions', label: 'Admissions' },
    { key: 'problems', label: 'Problems' },
    { key: 'diagnoses', label: 'Diagnoses' },
    { key: 'allergies', label: 'Allergies' },
    { key: 'vitals', label: 'Vitals' },
    { key: 'assessments', label: 'Assessments' },
    { key: 'orders', label: 'Orders' },
    { key: 'labResults', label: 'Lab Results' },
    { key: 'imaging', label: 'Imaging' },
    { key: 'pathology', label: 'Pathology' },
    { key: 'medications', label: 'Medications' },
    { key: 'medicationReconciliation', label: 'Med. Reconciliation' },
    { key: 'mar', label: 'MAR' },
    { key: 'carePlans', label: 'Care Plans' },
    { key: 'intakeOutput', label: 'Intake/Output' },
    { key: 'woundAssessments', label: 'Wound Assessments' },
    { key: 'procedures', label: 'Procedures' },
    { key: 'immunizations', label: 'Immunizations' },
    { key: 'devices', label: 'Devices' },
    { key: 'consents', label: 'Consents' },
    { key: 'referrals', label: 'Referrals' },
    { key: 'consultations', label: 'Consultations' },
    { key: 'documents', label: 'Documents' },
    { key: 'pregnancy', label: 'Pregnancy' },
    { key: 'alerts', label: 'Alerts' },
    { key: 'followUps', label: 'Follow-Ups' },
    { key: 'discharge', label: 'Discharge' },
    { key: 'clinicalNotes', label: 'Clinical Notes' },
    { key: 'anatomicalMap', label: 'Anatomical Map' },
    { key: 'history', label: 'Medical History' },
    { key: 'timeline', label: 'Timeline' },
    { key: 'fhirExport', label: 'FHIR Export' },
  ];

  protected readonly patientId = this.route.snapshot.paramMap.get('id');

  constructor() {
    if (this.patientId) {
      this.patientService.getById(this.patientId).subscribe((patient) => this.patient.set(patient));
    }

    const requestedTab = this.route.snapshot.queryParamMap.get('tab');

    if (requestedTab && this.tabs.some((tab) => tab.key === requestedTab)) {
      this.activeTab.set(requestedTab as ChartTab);
    }
  }
}
