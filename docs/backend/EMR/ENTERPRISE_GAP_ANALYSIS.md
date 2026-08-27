# EMR Enterprise Gap Analysis (2026-08-27 audit)

Audited against `EMR_ENTERPRISE_FUNCTIONAL_REQUIREMENTS.md` §1–107 + the structured-data policy.
Backend: 33 Emr entities / 29 features / 29 controllers. Frontend: 9 pages + 26 chart tabs.

## Frontend policy violations (~85 across 20 forms)

- **No autocomplete infrastructure exists** (one client-side p-autocomplete in assessments over 5
  hardcoded strings); gl-input free text is the default everywhere; **7 `window.prompt()` sites**
  capture clinical/audit reasons (alerts override, consultations accept-GUID/decline/cancel,
  encounters cancel, referrals decline/cancel).
- Safety-critical free text: allergen + reaction (allergies), medication name/strength/dose/
  frequency/duration/indication/discontinue-reason (medications), lab test/panel/unit/reference
  range/interpretation/lab (lab results), diagnosis code/system/display typed by hand (diagnoses),
  problem description uncoded (problems — code slots exist and are sent null; same for medical
  history and anatomical findings).
- Structural: orders tab has **no orderable selector** (type + typed indication only); imaging has
  no study selector; wounds worst offender (9 free-text descriptors); encounters free-type
  facility/department/location/reason/chief-complaint; referrals/consultations free-type specialty
  and reason; numeric-as-text: dose, strength, duration, consciousness score, lab unit/range,
  wound stage, care-plan target.
- Clean exemplars to copy: medication-reconciliation tab (fully compliant), vitals numerics,
  anatomical-map tab (structure picker + SVG map), clinical-notes dynamic renderer (except coded
  field types being routed to narrative).

## Backend coverage map (spec §, status)

COVERED: 6 timeline · 17 diagnoses · 18 notes (sign/cosign/amend/EIE) · 27 order lifecycle ·
41 consultations · 52 body map · 72 RBAC (54 emr:* codes) · 76 soft delete · 89 SSO · 94 concurrency.

PARTIAL: 2 patient (≈18 §2 fields missing: passport, external ids, Ar/En names, marital status,
nationality, secondary phone, country, occupation, language, emergency contact, guardian, Deceased,
VIP) · 4/5 chart+summary · 7 encounters (string facility/department/location; no admission/
appointment links) · 9 chief complaint · 11/13/14 histories (free strings) · 15 allergies (no Latex;
strings) · 16 problems (no severity/responsible) · 19 SOAP · 20 templates (no update/deactivate/
roles) · 21 vitals (no BMI) · 23–25 nursing (I/O category string, no shift totals) · 26 CPOE (**no
orderable item**) · 29–31 meds (no PRN/quantity/repeats; safety rules hardcoded, 2 alert types) ·
33–35 labs (strings; critical ack exists, no notify/escalate) · 36–37 radiology (no scheduling/
PACS adapter) · 42 referrals (no receiving facility) · 53 wounds (no infection signs/images) ·
54 documents (no version) · 56 forms engine (JSON only) · 63 alerts (no responsible role) ·
66 worklists (4 fixed, not configurable) · 67 dashboard (facility-wide) · 70 confidentiality
(no VIP/deceased) · 71 break-glass (audit-only, no grant/TTL) · 73/74 signing+amendments (notes+
pathology only) · 75 audit (views only on GetPatientById; no export/print) · 81 events (47 exist;
missing Admitted/Discharged/Procedure.Completed/Surgery.Completed/Discharge.Completed) ·
83/84 idempotency+correlation (workflow only) · 88 provider refs are bare Guids · 91 notifications.

MISSING: 3 duplicate/merge · 8 ADT (no Ward/Room/Bed/Admission/Transfer entities; transfer reason
event-only) · 10 HPI · 12 surgical history · 22 early-warning scores · 28 order sets · 32 MAR ·
38 procedures · 39 surgery/operative · 40 anesthesia · 43/44 ED+triage entity · 45 ICU · 48
immunizations · 51 devices/implants · 55 consents · 57/58 discharge mgmt+summary · 59 follow-ups ·
62 clinical tasks seam · 69 handover · 77 clinical search · 82 outbox · 85–87 billing/pharmacy/
inventory seams · 90 workflow seam (platform built; zero EMR references).

## Backend string→FK retrofit list (top of ~60)

Allergy.Allergen/ReactionDescription · MedicationOrder.{MedicationName,Generic,Brand,Strength,
Dose,Frequency,Duration,Timing,Indication,DiscontinuationReason} · LaboratoryResult.{TestName,
Panel,Unit,SpecimenInfo,PerformingLaboratory,ReferenceRange} · ClinicalOrder.{+OrderableItemId,
ClinicalIndication,CancellationReason} · ImagingStudy.{BodyPart→AnatomicalStructureId,Indication,
SourceFacility} · Encounter.{Facility,Department,Location,Reason,ChiefComplaint,+persist transfer/
cancel reasons} · Problem.Description · PastMedical/Family.Condition · FamilyHistory.Relationship ·
SocialHistory.Detail · Referral.{Specialty,Reason,Outcome,+ReceivingFacility} ·
Consultation.RequestedSpecialty · WoundAssessment.{WoundType,Location,Stage,Appearance,Exudate,
Odor,SurroundingSkin,Dressing,Treatment} · AnatomicalFinding.{FindingType,Position,Surface,Depth} ·
CarePlan.{ProblemDescription→ProblemId,Goal,Intervention,Target,ResponsibleTeam,Outcome} ·
IntakeOutputRecord.Category · VitalSigns.ConsciousnessScore · Assessment.AssessmentType ·
PathologyReport.{SpecimenDescription,Diagnosis} · ClinicalAlert.OverrideReason · Patient.{Gender,
City} · ClinicalNoteTemplate.{Specialty,Department} · ClinicalDocument.{Department,SourceFacility}.

Enums→configurable tables per policy §31 (worth migrating over time): EncounterType,
DispositionType, OrderType, ClinicalNoteType, DiagnosisType, MedicationRoute, AllergyCategory,
DocumentType, AlertType, LabDomain, ImagingModality, SocialHistoryCategory. (Kept as enums in this
pass — each is stable and small today; catalog `ClinicalCatalogItem` rows can shadow them later.)

## Execution order for this task

1. Reference foundation (entities done) → admin CRUD + lookup APIs + seeders + gl-lookup component
   + reference admin screens.
2. Safety-first retrofit: allergies, medications, labs, orders(+orderable), imaging, diagnoses/
   problems/history coded, referrals/consultations, wounds, encounters, misc; kill 7 prompt()s;
   numeric fixes.
3. Missing core domains: ADT (ward/room/bed/admission), procedures, MAR, immunizations, consents,
   devices/implants, follow-ups, structured discharge, triage.
4. Patient §2 completion (+deceased/VIP/emergency contact/guardian) & duplicate detection.
5. Chart/UX for the new domains + summary upgrades.
6. Seams: workflow (record correction, co-sign), notifications for critical results, missing
   domain events.
