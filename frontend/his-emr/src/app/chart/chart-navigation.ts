/**
 * The chart's section navigation (Master EMR Spec §9). Over forty equally-weighted areas in one
 * strip is unusable, so they are grouped the way a clinician works through a patient -- the
 * summary, the visit and stay, treatment and rehabilitation, the clinical assessment, orders and
 * results, drugs, nursing, and the documentation -- in a side menu where every area is one search
 * or one click away and a department's favourites sit on top (see chart-favorites.ts).
 */
import { BiologicalSex } from '../patients/patient.models';

export type ChartTab =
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
  | 'growth'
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
  | 'surgery'
  | 'immunizations'
  | 'devices'
  | 'consents'
  | 'accessLog'
  | 'corrections'
  | 'followUps'
  | 'appointments'
  | 'billing'
  | 'handovers'
  | 'nursingTasks'
  | 'outcomeMeasures'
  | 'physioAssessment'
  | 'discharge'
  | 'triage'
  | 'fhirExport';

export interface ChartTabDefinition {
  key: ChartTab;
  label: string;
  /** Read permission that owns this clinical area; the chart hides tabs the user cannot read. */
  permission: string;
  /**
   * Biological sexes this area can apply to. Omitted means "everyone". A male patient has no
   * obstetric record to read or write, so offering the tab is an invitation to file a pregnancy
   * against the wrong chart -- and it is noise on every male chart in the hospital.
   *
   * Unknown and Other are always included: the point is to remove an impossible tab, not to decide
   * on a patient's behalf what is possible from an incomplete record.
   */
  appliesToSexes?: readonly BiologicalSex[];
}

export interface ChartGroup {
  key: string;
  label: string;
  /** PrimeIcons class drawn before the group's name in the chart's section menu. */
  icon: string;
  tabs: ChartTabDefinition[];
}

export const CHART_GROUPS: ChartGroup[] = [
  {
    key: 'summary',
    label: 'Summary',
    icon: 'pi-id-card',
    tabs: [
      { key: 'overview', label: 'Overview', permission: 'emr:patients:read' },
      { key: 'timeline', label: 'Timeline', permission: 'emr:timeline:read' },
    ],
  },
  {
    key: 'stay',
    label: 'Visits & Stay',
    icon: 'pi-clipboard',
    tabs: [
      { key: 'encounters', label: 'Encounters', permission: 'emr:encounters:read' },
      { key: 'triage', label: 'Triage', permission: 'emr:triage:read' },
      { key: 'admissions', label: 'Admissions', permission: 'emr:adt:read' },
      { key: 'discharge', label: 'Discharge', permission: 'emr:discharge:read' },
      { key: 'appointments', label: 'Appointments', permission: 'emr:appointments:read' },
      { key: 'followUps', label: 'Follow-Ups', permission: 'emr:follow-ups:read' },
    ],
  },
  {
    key: 'treatment',
    label: 'Treatment & Rehab',
    icon: 'pi-calendar-plus',
    tabs: [
      { key: 'physioAssessment', label: 'Physiotherapy Assessment', permission: 'emr:physio-assessments:read' },
      { key: 'carePlans', label: 'Care Plans', permission: 'emr:care-plans:read' },
      { key: 'outcomeMeasures', label: 'Rehab Outcomes', permission: 'emr:outcome-measures:read' },
      { key: 'procedures', label: 'Procedures', permission: 'emr:procedures:read' },
      { key: 'surgery', label: 'Surgery', permission: 'emr:surgery:read' },
      { key: 'devices', label: 'Devices & Implants', permission: 'emr:devices:read' },
      { key: 'referrals', label: 'Referrals', permission: 'emr:referrals:read' },
      { key: 'consultations', label: 'Consultations', permission: 'emr:consultations:read' },
    ],
  },
  {
    key: 'clinical',
    label: 'Clinical Assessment',
    icon: 'pi-plus-circle',
    tabs: [
      { key: 'problems', label: 'Problems', permission: 'emr:problems:read' },
      { key: 'diagnoses', label: 'Diagnoses', permission: 'emr:diagnoses:read' },
      { key: 'allergies', label: 'Allergies', permission: 'emr:allergies:read' },
      { key: 'alerts', label: 'Alerts', permission: 'emr:alerts:read' },
      { key: 'vitals', label: 'Vital Signs', permission: 'emr:vitals:read' },
      { key: 'assessments', label: 'Assessments', permission: 'emr:assessments:read' },
      { key: 'anatomicalMap', label: 'Body Map', permission: 'emr:anatomical-findings:read' },
      { key: 'history', label: 'Medical History', permission: 'emr:history:read' },
      { key: 'growth', label: 'Growth', permission: 'emr:vitals:read' },
      { key: 'immunizations', label: 'Immunizations', permission: 'emr:immunizations:read' },
      {
        key: 'pregnancy',
        label: 'Pregnancy',
        permission: 'emr:pregnancy:read',
        appliesToSexes: ['Female', 'Unknown', 'Other'],
      },
    ],
  },
  {
    key: 'orders',
    label: 'Orders & Results',
    icon: 'pi-file-check',
    tabs: [
      { key: 'orders', label: 'Orders', permission: 'emr:orders:read' },
      { key: 'labResults', label: 'Laboratory', permission: 'emr:lab-results:read' },
      { key: 'imaging', label: 'Radiology', permission: 'emr:imaging:read' },
      { key: 'pathology', label: 'Pathology', permission: 'emr:pathology:read' },
    ],
  },
  {
    key: 'medications',
    label: 'Medications',
    icon: 'gl-pi-pill',
    tabs: [
      { key: 'medications', label: 'Medications', permission: 'emr:medications:read' },
      { key: 'mar', label: 'MAR', permission: 'emr:mar:read' },
      { key: 'medicationReconciliation', label: 'Reconciliation', permission: 'emr:medication-reconciliation:read' },
    ],
  },
  {
    key: 'nursing',
    label: 'Nursing',
    icon: 'pi-heart',
    tabs: [
      { key: 'nursingTasks', label: 'Nursing Tasks', permission: 'emr:nursing-tasks:read' },
      { key: 'intakeOutput', label: 'Intake / Output', permission: 'emr:intake-output:read' },
      { key: 'woundAssessments', label: 'Wounds', permission: 'emr:wound-assessments:read' },
      { key: 'handovers', label: 'Handovers', permission: 'emr:handover:read' },
    ],
  },
  {
    // The record-keeping areas a clinician opens least often.
    key: 'documentation',
    label: 'Documentation',
    icon: 'pi-folder',
    tabs: [
      { key: 'clinicalNotes', label: 'Clinical Notes', permission: 'emr:clinical-notes:read' },
      { key: 'documents', label: 'Documents', permission: 'emr:documents:read' },
      { key: 'consents', label: 'Consents', permission: 'emr:consents:read' },
      { key: 'billing', label: 'Billing', permission: 'billing:patient-charges:read' },
      { key: 'corrections', label: 'Corrections', permission: 'emr:record-corrections:read' },
      { key: 'accessLog', label: 'Access Log', permission: 'emr:audit:read' },
      { key: 'fhirExport', label: 'FHIR Export', permission: 'emr:patients:read' },
    ],
  },
];

const GROUP_BY_TAB = new Map<ChartTab, string>(
  CHART_GROUPS.flatMap((group) =>
    group.tabs.map((tab) => [tab.key, group.key] as const),
  ),
);

export function isChartTab(
  value: string | null | undefined,
): value is ChartTab {
  return (
    value !== null && value !== undefined && GROUP_BY_TAB.has(value as ChartTab)
  );
}

export function groupForTab(tab: ChartTab): string {
  return GROUP_BY_TAB.get(tab) ?? CHART_GROUPS[0].key;
}

/**
 * Whether a tab applies to a patient of this biological sex. A null sex (the chart has not loaded
 * the patient yet) keeps everything visible rather than flickering tabs in as the record arrives.
 */
export function tabAppliesToSex(
  tab: ChartTabDefinition,
  sex: BiologicalSex | null,
): boolean {
  return (
    tab.appliesToSexes === undefined ||
    sex === null ||
    tab.appliesToSexes.includes(sex)
  );
}
