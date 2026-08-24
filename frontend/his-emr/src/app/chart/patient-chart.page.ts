import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { TabsModule } from 'primeng/tabs';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { Patient } from '../patients/patient.models';
import { PatientService } from '../patients/patient.service';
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
  | 'alerts';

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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="patient-chart">
        <his-emr-patient-header [patient]="patient()" />

        @if (patientId; as id) {
          <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" [scrollable]="true" class="patient-chart__tabs">
            <p-tablist>
              @for (tab of tabs; track tab.key) {
                <p-tab [value]="tab.key">{{ tab.label }}</p-tab>
              }
            </p-tablist>
          </p-tabs>

          <div class="patient-chart__content">
            @switch (activeTab()) {
              @case ('overview') {
                <his-emr-overview-tab [patientId]="id" />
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
            }
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class PatientChartPage {
  private readonly patientService = inject(PatientService);
  private readonly route = inject(ActivatedRoute);

  protected readonly patient = signal<Patient | null>(null);
  protected readonly activeTab = signal<ChartTab>('overview');

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as ChartTab);
    }
  }

  protected readonly tabs: { key: ChartTab; label: string }[] = [
    { key: 'overview', label: 'Overview' },
    { key: 'encounters', label: 'Encounters' },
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
    { key: 'carePlans', label: 'Care Plans' },
    { key: 'intakeOutput', label: 'Intake/Output' },
    { key: 'woundAssessments', label: 'Wound Assessments' },
    { key: 'referrals', label: 'Referrals' },
    { key: 'consultations', label: 'Consultations' },
    { key: 'documents', label: 'Documents' },
    { key: 'pregnancy', label: 'Pregnancy' },
    { key: 'alerts', label: 'Alerts' },
    { key: 'clinicalNotes', label: 'Clinical Notes' },
    { key: 'anatomicalMap', label: 'Anatomical Map' },
    { key: 'history', label: 'Medical History' },
    { key: 'timeline', label: 'Timeline' },
  ];

  protected readonly patientId = this.route.snapshot.paramMap.get('id');

  constructor() {
    if (this.patientId) {
      this.patientService.getById(this.patientId).subscribe((patient) => this.patient.set(patient));
    }
  }
}
