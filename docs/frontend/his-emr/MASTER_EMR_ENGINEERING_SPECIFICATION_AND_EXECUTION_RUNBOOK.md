# MASTER EMR ENGINEERING SPECIFICATION & EXECUTION RUNBOOK

## Enterprise-Grade Electronic Medical Record Platform

---

# 0. DOCUMENT PURPOSE

This document is the **master engineering specification, implementation contract, architecture guide, clinical requirements reference, execution runbook, and validation checklist** for building the Electronic Medical Record (EMR) subsystem of a much larger Hospital Information System (HIS).

This document is **not** a request to generate an entire system in one operation.

It must be treated as a persistent project specification that an engineering AI agent, development team, reviewer, tester, or architect can follow **phase by phase**.

The implementation agent MUST:

1. Read the entire specification before implementing anything.
2. Inspect and understand the existing project architecture.
3. Respect the existing backend foundation.
4. Produce an implementation plan.
5. Divide work into controlled phases.
6. Complete each phase independently.
7. Validate every phase before continuing.
8. Never skip requirements merely because they are complex.
9. Never silently simplify clinical workflows.
10. Never introduce incompatible infrastructure without explicit architectural justification.
11. Never assume that a missing feature is unnecessary.
12. Never replace existing project conventions with arbitrary new conventions.
13. Never attempt to integrate unfinished external HIS subsystems unless explicitly instructed.
14. Maintain integration readiness at all times.
15. Treat patient safety, clinical data integrity, security, auditability, and longitudinal medical history as first-class architectural requirements.

The final objective is an **enterprise-grade, hospital-ready, longitudinal EMR platform**, not a simple patient-notes application.

---

# 1. SYSTEM VISION

The EMR shall provide a complete electronic clinical representation of a patient's medical life inside the healthcare organization.

The central concept of the system shall be:

# Patient Clinical Chart

The Patient Clinical Chart must become the clinician's main clinical workspace and the authoritative longitudinal view of the patient's medical information.

A clinician opening a patient chart must be able to understand:

* Who the patient is.
* Why the patient is receiving care.
* What conditions the patient currently has.
* What conditions the patient previously had.
* What happened during previous visits.
* How the patient's condition progressed over time.
* What treatments were attempted.
* Which treatments succeeded or failed.
* What medications the patient currently uses.
* What medications were previously used.
* What allergies or contraindications exist.
* What laboratory investigations were performed.
* What radiology investigations were performed.
* What procedures and operations were performed.
* What medical images and documents exist.
* What follow-up plans were established.
* Whether those follow-ups happened.
* What clinical findings exist on specific body parts or organs.
* What clinical warnings require immediate attention.
* Which clinicians participated in care.
* Where and when each clinical event occurred.

The chart must provide both:

1. **Current clinical state**
2. **Complete longitudinal clinical history**

The system must never treat each hospital encounter as an isolated data island.

---

# 2. CORE ENGINEERING PRINCIPLES

The implementation MUST follow the following principles.

## 2.1 Patient-Centered Architecture

Clinical information shall be organized around the patient, not around individual database screens.

Every appropriate clinical record must ultimately be traceable to:

* Patient
* Encounter
* Date/time
* Clinical author
* Responsible provider
* Facility
* Department
* Clinical context
* Record type
* Source
* Version
* Status

---

## 2.2 Longitudinal Record First

The system must preserve the evolution of patient health across time.

The design must support questions such as:

* What was the patient's condition six months ago?
* What treatment was prescribed at that time?
* What happened afterward?
* Did symptoms improve?
* Did laboratory markers change?
* Did imaging findings change?
* Was the treatment changed?
* Was the patient admitted?
* Was surgery eventually required?
* Which diagnosis became confirmed later?
* When was a chronic disease first detected?

The database model must therefore preserve history instead of simply overwriting current values.

---

## 2.3 Structured Clinical Data + Clinical Narrative

Do not force all clinical information into free text.

Use structured data wherever clinically appropriate.

Examples:

* Diagnosis codes
* Anatomical site
* Laterality
* Severity
* Status
* Vital values
* Medication dose
* Laboratory values
* Allergy reaction
* Procedure
* Encounter
* Clinical observation

At the same time, clinicians must retain the ability to document narrative information where structured models are insufficient.

Structured data and narrative documentation must coexist.

---

## 2.4 Traceability

Every clinically meaningful piece of information must retain provenance.

At minimum track, where relevant:

* CreatedAt
* CreatedBy
* UpdatedAt
* UpdatedBy
* Author
* EnteredBy
* VerifiedBy
* ApprovedBy
* SignedBy
* SignedAt
* Facility
* Department
* Encounter
* Original source
* Source system
* Version
* Correction reason
* Amendment reason

---

## 2.5 Clinical Safety

Patient safety overrides convenience.

Clinical information must not disappear because a record was modified.

Critical warnings must never be hidden merely because another screen is open.

Potentially dangerous actions must require appropriate validation.

The system must distinguish between:

* Informational notification
* Clinical warning
* Important warning
* Severe warning
* Critical safety alert

---

# 3. EXISTING PLATFORM RULE

The EMR is being developed inside an existing shared HIS engineering foundation.

The agent MUST NOT redesign the shared backend foundation before inspecting it.

Before implementation:

1. Inspect the existing solution.
2. Identify architectural layers.
3. Identify base entities.
4. Identify auditing mechanisms.
5. Identify soft-delete implementation.
6. Identify authentication infrastructure.
7. Identify authorization infrastructure.
8. Identify CQRS conventions if present.
9. Identify repository/data-access conventions.
10. Identify API response conventions.
11. Identify ProblemDetails/error conventions.
12. Identify pagination standards.
13. Identify validation mechanisms.
14. Identify logging mechanisms.
15. Identify dependency injection conventions.
16. Identify testing conventions.
17. Identify database migration conventions.
18. Identify naming conventions.

Reuse the existing foundation whenever technically appropriate.

Do NOT create competing duplicate infrastructure such as:

* Second auditing framework
* Second authentication framework
* Second result wrapper
* Second paging model
* Second generic repository
* Second exception middleware
* Second permission system

unless an explicit architectural reason exists.

---

# 4. CURRENT INTEGRATION BOUNDARY

The larger HIS contains additional major subsystems.

The EMR must currently be developed as a complete and independently testable clinical subsystem.

Do NOT prematurely implement deep coupling with unfinished systems.

Instead:

* Define clear integration boundaries.
* Define interfaces.
* Define API contracts.
* Define domain events where useful.
* Define external identifiers.
* Define adapters.
* Keep infrastructure replaceable.

Future integration must not require rewriting the clinical domain.

---

# 5. REQUIRED DOMAIN ARCHITECTURE

The EMR shall be divided into clear bounded clinical domains.

At minimum evaluate and implement the following domains:

1. Patient Clinical Chart
2. Clinical Encounters
3. Clinical Timeline
4. Problem List
5. Diagnoses
6. Anatomical Findings / Body Mapping
7. Clinical Documentation
8. Clinical Templates
9. Vital Signs
10. Allergies
11. Adverse Reactions
12. Medications
13. Medication Reconciliation
14. Physician Orders
15. Laboratory Results
16. Radiology / Medical Imaging
17. Pathology Results
18. Procedures
19. Surgical History
20. Operative Records
21. Nursing Documentation
22. Nursing Assessments
23. Care Plans
24. Intake and Output
25. Inpatient Clinical Care
26. Emergency Clinical Care
27. Outpatient Clinical Care
28. Follow-Up Management
29. Referrals
30. Consultations
31. Discharge Management
32. Immunizations
33. Medical History
34. Family History
35. Social History
36. Functional Assessments
37. Risk Assessments
38. Clinical Alerts
39. Clinical Decision Support
40. Clinical Attachments
41. Medical Documents
42. Consent Records
43. Clinical Tasks
44. Clinical Communications
45. Clinical Forms
46. Clinical Coding
47. Clinical Search
48. Clinical Reporting
49. Clinical Audit
50. Interoperability

Avoid giant service classes or giant entities covering all domains.

---

# 6. PATIENT CLINICAL CHART

The Patient Clinical Chart is the most important screen and domain in the EMR.

It must function as a:

* Clinical command center
* Longitudinal medical record
* Clinical navigation hub
* Patient safety dashboard
* Medical history repository
* Clinical documentation workspace

The user must not need to navigate across unrelated modules to understand the patient's clinical condition.

---

# 7. PATIENT CHART HEADER

The chart header must remain available or easily accessible while navigating the record.

Display appropriate information such as:

* Patient full name
* Medical Record Number
* Other identifiers
* Profile image if allowed
* Age
* Date of birth
* Biological sex where clinically relevant
* Gender information where required
* Blood type if known
* Current location
* Current admission status
* Current ward
* Current room
* Current bed
* Primary physician
* Current encounter
* Critical allergies
* Important clinical alerts
* Infection/isolation alerts
* Fall-risk indicator
* Code-status indicator when applicable

Prevent accidental documentation under the wrong patient.

Use strong patient-context indicators.

---

# 8. PATIENT CHART TAB ARCHITECTURE

The chart must use a configurable tabbed architecture.

Recommended primary tabs include:

1. Overview
2. Timeline
3. Encounters
4. Follow-Up
5. Problems & Diagnoses
6. Anatomical Map
7. Medical History
8. Allergies
9. Medications
10. Vitals
11. Clinical Notes
12. Orders
13. Laboratory
14. Radiology & Imaging
15. Pathology
16. Procedures
17. Operations
18. Nursing
19. Care Plans
20. Referrals
21. Consultations
22. Immunizations
23. Documents
24. Attachments
25. Discharge History
26. Assessments
27. Alerts
28. Consents
29. Clinical Tasks

Tabs must support configuration according to:

* Clinical role
* Specialty
* Facility
* Encounter type
* Permissions
* Patient context

Avoid loading the entire patient history in one initial request.

Implement lazy loading and efficient APIs.

---

# 9. PATIENT OVERVIEW / CLINICAL SUMMARY

The Overview tab must provide an immediate high-value clinical summary.

Include where appropriate:

## Patient Snapshot

* Demographics
* Current encounter
* Location
* Responsible care team

## Active Problems

* Current diagnoses
* Chronic illnesses
* Important unresolved problems

## Allergies

* All active allergies
* Reaction
* Severity
* Criticality

## Medications

* Current medications
* Recently changed medications

## Recent Vitals

* Blood pressure
* Heart rate
* Respiratory rate
* Temperature
* SpO2
* Weight
* BMI
* Pain score

## Recent Results

* Important laboratory results
* Abnormal results
* Critical values

## Recent Imaging

* Latest studies
* Key impressions

## Recent Encounters

Show the most recent encounters.

## Upcoming Follow-Ups

Show due or upcoming follow-up requirements.

## Alerts

Show critical safety information prominently.

The summary must be concise enough to understand rapidly while still allowing drill-down into the complete record.

---

# 10. LONGITUDINAL CLINICAL TIMELINE

Implement a powerful chronological patient timeline.

Timeline events may include:

* Encounter started
* Outpatient visit
* Emergency visit
* Admission
* Transfer
* Discharge
* Diagnosis
* Problem identified
* Medication started
* Medication stopped
* Medication changed
* Allergy recorded
* Laboratory result
* Imaging study
* Imaging report
* Pathology result
* Procedure
* Surgery
* Consultation
* Referral
* Clinical note
* Follow-up visit
* Vaccination
* Clinical alert
* Uploaded medical document
* Clinical photograph
* Anatomical finding
* Major change in condition

Every event should provide:

* Date/time
* Event type
* Short description
* Provider
* Department
* Facility
* Encounter link
* Status
* Drill-down capability

Timeline filters shall include:

* Date range
* Facility
* Department
* Specialty
* Provider
* Encounter type
* Event type
* Clinical category

Allow grouping by:

* Day
* Week
* Month
* Encounter
* Admission

The timeline must remain performant for patients with decades of medical history.

---

# 11. FOLLOW-UP AND CONDITION PROGRESSION

Follow-up must be a first-class clinical feature.

Do not model follow-up as a simple appointment note.

A follow-up plan must support:

* Patient
* Responsible provider
* Original encounter
* Related diagnosis/problem
* Follow-up reason
* Required timeframe
* Target date
* Instructions
* Tests required before follow-up
* Specialty
* Priority
* Status

Possible statuses:

* Planned
* Scheduled
* Due
* Completed
* Missed
* Cancelled
* Rescheduled
* No longer required

Progress documentation shall support:

* Improved
* Stable
* Worsened
* Resolved
* Relapsed
* Unknown

Clinicians should be able to compare current state against previous follow-ups.

Support condition-specific trend visualization.

---

# 12. INTERACTIVE ANATOMICAL BODY MAPPING

A major required feature is an advanced visual anatomical clinical mapping system.

This must NOT be implemented as a decorative body image with arbitrary text markers.

It must represent structured clinical information.

---

# 13. BODY MAP USER EXPERIENCE

Provide interactive anatomical visualization supporting appropriate views such as:

* Anterior body
* Posterior body
* Left side
* Right side
* Skeleton
* Major joints
* Major organs
* Musculoskeletal structures
* Dermatological surface
* Additional specialty layers where appropriate

Possible selectable areas include:

* Head
* Brain
* Eye
* Ear
* Nose
* Jaw
* Neck
* Shoulder
* Arm
* Elbow
* Wrist
* Hand
* Finger
* Chest
* Heart
* Lung
* Abdomen
* Liver
* Gallbladder
* Pancreas
* Spleen
* Kidney
* Stomach
* Intestine
* Pelvis
* Spine
* Hip
* Thigh
* Knee
* Leg
* Ankle
* Foot
* Skin regions

This list is not exhaustive.

---

# 14. STRUCTURED ANATOMICAL FINDINGS

An anatomical clinical finding should support fields including:

* PatientId
* EncounterId
* AnatomicalStructureId
* AnatomicalRegion
* AnatomicalSystem
* Laterality
* Position
* Surface
* Depth where appropriate
* Finding category
* Finding type
* Symptom
* Sign
* Suspected diagnosis
* Confirmed diagnosis
* Severity
* Clinical status
* Verification status
* Onset date
* Resolution date
* Duration
* Description
* Clinician notes
* Coded terminology
* Related images
* Related imaging studies
* Related documents
* Related procedures
* Related diagnoses
* Author
* Created timestamp
* Updated timestamp

Example:

Right Knee
→ Pain
→ Severe
→ Suspected ACL injury
→ MRI ordered
→ ACL tear confirmed
→ Surgery later performed
→ Follow-up improving

Another example:

Liver
→ Cirrhotic changes
→ Chronic
→ Confirmed cirrhosis
→ Related laboratory results
→ Related ultrasound
→ Related hepatology follow-up

---

# 15. BODY MAP VERSION HISTORY

The body map must become longitudinal.

A clinician should be able to view:

* Current findings
* Previous findings
* Resolved findings
* Changes between dates
* Findings during a selected encounter

Do not delete historical findings when they resolve.

Mark their clinical status.

---

# 16. BODY MAP DATA MODEL RULE

Never store only screen coordinates such as X/Y coordinates.

Screen coordinates may be stored as presentation metadata, but the clinical meaning must use structured anatomical identifiers.

Separately model:

1. Anatomical concept
2. Clinical finding
3. Visual annotation

This allows the clinical data to survive future replacement of the body-map UI.

---

# 17. MEDICAL HISTORY

Provide structured historical sections.

## Past Medical History

Examples:

* Hypertension
* Diabetes
* Heart disease
* Respiratory disease
* Kidney disease
* Neurological disorders
* Cancer
* Autoimmune disease

## Past Surgical History

Record:

* Procedure
* Surgery
* Date
* Hospital
* Surgeon when known
* Indication
* Outcome
* Complications
* Operative report
* Attachments

## Family History

Support:

* Relationship
* Condition
* Age of onset
* Relevant notes

## Social History

Potential data:

* Smoking
* Tobacco history
* Alcohol
* Substance use
* Occupation
* Living situation
* Exposure risks
* Physical activity
* Diet
* Travel history when clinically relevant

Use configurable fields according to jurisdiction and clinical policy.

---

# 18. PROBLEM LIST

Maintain a longitudinal problem list.

Each problem should support:

* Clinical description
* Coded diagnosis
* Onset
* Severity
* Status
* Active/inactive
* Chronic/acute
* Anatomical site
* Laterality
* Certainty
* Responsible provider
* Related encounter
* Date identified
* Date resolved
* Notes

Problem statuses may include:

* Active
* Inactive
* Resolved
* Recurrence
* Remission
* Unknown

Never simply erase resolved problems.

---

# 19. DIAGNOSIS MANAGEMENT

Support:

* Working diagnosis
* Differential diagnosis
* Provisional diagnosis
* Confirmed diagnosis
* Ruled-out diagnosis
* Final diagnosis
* Admission diagnosis
* Discharge diagnosis
* Primary diagnosis
* Secondary diagnosis
* Complications
* Comorbidities

Support multiple coding systems.

Record:

* Code
* Code system
* Code system version
* Description
* Clinical text
* Status
* Verification
* Date
* Provider
* Encounter

---

# 20. ALLERGIES AND INTOLERANCES

Support:

* Medication allergy
* Food allergy
* Environmental allergy
* Contrast allergy
* Other clinical intolerance

Record:

* Allergen
* Category
* Reaction
* Severity
* Criticality
* Onset
* Verification
* Status
* Notes
* Source
* Recorder

Critical allergies must be prominently visible.

Allergy updates must be audited.

---

# 21. VITAL SIGNS

Support common clinical observations such as:

* Temperature
* Blood pressure
* Heart rate
* Respiratory rate
* Oxygen saturation
* Weight
* Height
* BMI
* Pain score
* Blood glucose where applicable
* Consciousness score where applicable

Support:

* Timestamp
* Measurement location
* Position
* Device when relevant
* Unit
* Source
* Recorded by
* Validation
* Abnormal flag

Provide longitudinal trends.

---

# 22. CLINICAL DOCUMENTATION ENGINE

Do not hard-code every note format.

Implement a configurable clinical documentation framework.

Support note categories such as:

* SOAP note
* History & Physical
* Progress note
* Consultation note
* Follow-up note
* Nursing note
* Procedure note
* Operative note
* Emergency note
* Discharge summary
* Transfer note
* Admission note
* Specialist note

---

# 23. CLINICAL NOTE LIFE CYCLE

Clinical documentation shall support states such as:

* Draft
* Completed
* Signed
* Cosigned
* Amended
* Corrected
* Cancelled/entered-in-error where legally appropriate

Once a legally finalized note is signed, modification must follow controlled amendment rules.

Do not silently rewrite signed documentation.

Preserve:

* Original content
* Amendments
* Timestamp
* Author
* Signature
* Amendment reason

---

# 24. CLINICAL TEMPLATE ENGINE

Implement reusable clinical templates.

Templates may vary by:

* Specialty
* Department
* Provider
* Facility
* Encounter type

Template controls may include:

* Text
* Numeric input
* Date
* Time
* Dropdown
* Multi-select
* Checkbox
* Radio selection
* Coded concept
* Diagnosis search
* Body location
* Medication
* Laboratory observation
* Repeating sections
* Calculated value
* Signature

Templates must be versioned.

Historical clinical documents must continue referencing the template version used at the time.

---

# 25. OUTPATIENT WORKFLOW

Support a complete outpatient clinical encounter.

Typical workflow:

1. Patient selected.
2. Encounter opened.
3. Reason for visit documented.
4. Chief complaint recorded.
5. History taken.
6. Vitals reviewed.
7. Examination documented.
8. Problems reviewed.
9. Allergies reviewed.
10. Medication reconciliation performed.
11. Assessment documented.
12. Diagnosis entered.
13. Orders created.
14. Prescription prepared.
15. Treatment plan documented.
16. Follow-up established.
17. Patient instructions created.
18. Encounter completed.

Do not force all specialties to use exactly the same form.

---

# 26. INPATIENT CLINICAL CARE

Support inpatient medical workflows including:

* Admission clinical assessment
* Admission diagnosis
* Daily progress notes
* Ward rounds
* Nursing assessments
* Physician orders
* Medication administration references
* Care plans
* Intake/output
* Vitals
* Clinical observations
* Consultation requests
* Procedures
* Transfers
* Discharge planning
* Discharge documentation

Represent patient location history.

Track transfer:

Ward A
→ ICU
→ Ward B
→ Discharge

---

# 27. EMERGENCY DEPARTMENT

Support emergency workflows including:

* Arrival
* Triage
* Acuity
* Chief complaint
* Initial assessment
* Trauma information
* Vitals
* Pain
* Emergency orders
* Emergency medication
* Procedures
* Resuscitation documentation where applicable
* Consultations
* Observation
* Admission decision
* Discharge decision
* Transfer
* Left without being seen
* Left against medical advice where policy permits

Preserve emergency timestamps for operational and clinical auditing.

---

# 28. TRIAGE

Triage should support configurable scoring and classifications.

Record:

* Arrival time
* Triage time
* Complaint
* Vital signs
* Pain
* Consciousness
* Acuity category
* Risk flags
* Triage notes
* Triage clinician

Never silently calculate a clinical score without preserving the inputs used.

---

# 29. NURSING MODULE

Nursing documentation is a core EMR domain.

Support:

* Initial nursing assessment
* Reassessment
* Nursing progress notes
* Nursing care plan
* Fall risk
* Pressure injury risk
* Pain assessment
* Mobility
* Nutrition
* Skin assessment
* Activities of daily living
* Neurological observations
* Respiratory observations
* Intake/output
* Fluid balance
* Wound documentation
* Device/tube/catheter tracking
* Nursing tasks
* Shift handover
* Escalation

---

# 30. CARE PLANS

Care plans shall support:

* Identified problem
* Goal
* Target
* Intervention
* Responsible person/team
* Planned date
* Review date
* Progress
* Outcome
* Status

Allow multidisciplinary care plans.

---

# 31. INTAKE AND OUTPUT

Support:

## Intake

* Oral
* IV
* Enteral
* Other

## Output

* Urine
* Drain
* Stool
* Vomit
* Other

Provide shift totals and daily totals where required.

---

# 32. WOUND DOCUMENTATION

Support longitudinal wound management.

Record:

* Anatomical location
* Wound type
* Dimensions
* Depth
* Stage/classification
* Appearance
* Exudate
* Odor
* Surrounding skin
* Pain
* Treatment
* Dressing
* Clinical images
* Follow-up

Use body-map integration where appropriate.

---

# 33. PHYSICIAN ORDER ENTRY

Provide structured physician order management.

Possible orders:

* Laboratory
* Imaging
* Medication
* Procedure
* Consultation
* Diet
* Activity
* Monitoring
* Nursing
* Respiratory therapy
* Other clinical orders

Each order should include:

* Patient
* Encounter
* Ordering provider
* Order type
* Priority
* Ordered date/time
* Requested date/time
* Clinical indication
* Instructions
* Status
* Cancellation reason
* Related diagnosis

---

# 34. ORDER LIFE CYCLE

Support lifecycle such as:

* Draft
* Placed
* Accepted
* Scheduled
* In progress
* Completed
* Resulted
* Cancelled
* Discontinued

Exact states may vary by order type.

Keep state transitions explicit and audited.

---

# 35. LABORATORY CLINICAL RESULTS

The EMR must provide complete visibility of patient laboratory history.

The EMR is not required to duplicate the internal operation of a separate Laboratory Information System unless explicitly requested.

However, the patient chart MUST support laboratory clinical records including:

* Laboratory order
* Test
* Panel
* Specimen information
* Collection date/time
* Result date/time
* Numeric result
* Text result
* Unit
* Reference range
* Abnormal flag
* Critical flag
* Interpretation
* Result status
* Ordering provider
* Performing laboratory
* Verification
* Corrected result
* Comments
* Attachments

Support:

* Hematology
* Chemistry
* Microbiology
* Serology
* Immunology
* Blood bank references
* Cytology
* Molecular diagnostics
* Other laboratory domains

---

# 36. LABORATORY RESULT TRENDS

Allow longitudinal comparison.

Example:

HbA1c:

Date 1 → 9.2
Date 2 → 8.0
Date 3 → 6.9

Allow plotting where clinically useful.

Handle:

* Different units
* Different reference ranges
* Result correction
* Missing values
* External results

Never compare incompatible units blindly.

---

# 37. CRITICAL LAB VALUES

Support configurable critical-value rules.

A critical result must be capable of triggering:

* Clinical alert
* Acknowledgement workflow
* Notification
* Escalation

Track:

* Recipient
* Notification time
* Acknowledgement
* Acknowledgement time
* Escalation

---

# 38. RADIOLOGY AND MEDICAL IMAGING

The patient chart must support complete imaging history.

Include:

* X-Ray
* CT
* MRI
* Ultrasound
* Mammography
* Fluoroscopy
* Nuclear medicine
* PET
* Other modalities

For every imaging study support:

* Study identifier
* Modality
* Body part
* Laterality
* Requested date
* Performed date
* Ordering provider
* Indication
* Study status
* Radiologist
* Report
* Impression
* Findings
* Related diagnosis
* Images/study reference

---

# 39. MEDICAL IMAGE ACCESS

Do not treat an X-ray as an ordinary random attachment if medical imaging infrastructure is available.

The architecture must be capable of supporting:

* DICOM
* DICOM metadata
* Study
* Series
* Instance
* PACS references
* DICOMweb where appropriate

Evaluate support for:

* QIDO-RS
* WADO-RS
* STOW-RS

according to actual integration requirements.

The patient chart must allow a clinician to navigate from an imaging report to the associated images when permissions allow.

---

# 40. EXTERNAL MEDICAL IMAGES

Support importing or referencing studies performed outside the hospital.

Preserve:

* Source facility
* Acquisition date
* Modality
* Report
* Import source
* Verification status

Do not falsely represent imported external data as internally generated data.

---

# 41. PATHOLOGY

Support pathology records including:

* Specimen
* Collection
* Gross description
* Microscopic description
* Diagnosis
* Final interpretation
* Pathologist
* Report
* Attachments
* Images where appropriate
* Amendments

Maintain version history for corrected pathology reports.

---

# 42. MEDICATION MANAGEMENT

The Patient Chart must support full medication history.

Include:

* Active medications
* Previous medications
* Home medications
* Inpatient medications
* Discontinued medications
* Medication history
* Medication reconciliation

Medication record data may include:

* Medication
* Generic name
* Brand where applicable
* Strength
* Dose
* Unit
* Route
* Frequency
* Timing
* Duration
* Start date
* End date
* Indication
* Prescriber
* Status
* Instructions

---

# 43. MEDICATION RECONCILIATION

Support reconciliation at transitions such as:

* Admission
* Transfer
* Discharge
* Outpatient review

Allow classification:

* Continue
* Stop
* Modify
* Hold
* Replace
* Unknown

Preserve who performed reconciliation.

---

# 44. MEDICATION SAFETY

The architecture must support validation for:

* Known allergies
* Duplicate medication
* Duplicate therapeutic class
* Dose limits
* Drug-drug interaction
* Drug-disease interaction
* Renal considerations
* Hepatic considerations
* Pregnancy considerations
* Pediatric considerations

Do NOT fabricate pharmacological knowledge.

If an approved drug knowledge base is unavailable, build the integration architecture and clearly identify which checks require a trusted external knowledge source.

Clinical safety logic must be evidence-based and configurable.

---

# 45. PROCEDURES

Record procedures including:

* Procedure type
* Date/time
* Indication
* Performing clinician
* Assistants
* Site
* Laterality
* Technique
* Findings
* Outcome
* Complications
* Notes
* Related diagnosis
* Attachments

---

# 46. SURGICAL HISTORY

Previous surgeries must remain visible from the patient's longitudinal file.

Support both:

* Internal surgeries
* External historical surgeries

Historical surgeries should not require a full internal operative workflow when detailed historical data is unavailable.

---

# 47. OPERATIVE RECORD

For operations performed inside the organization support:

* Preoperative diagnosis
* Postoperative diagnosis
* Procedure
* Surgeon
* Assistants
* Anesthesia
* Operation date/time
* Surgical site
* Laterality
* Findings
* Technique
* Implants
* Specimens
* Blood loss
* Complications
* Outcome
* Postoperative plan
* Operative report
* Attachments

---

# 48. PERIOPERATIVE AND ANESTHESIA READINESS

Design extension points for:

* Pre-anesthesia assessment
* ASA classification
* Airway assessment
* Anesthesia plan
* Intraoperative monitoring
* Medications
* Fluids
* Events
* Recovery assessment
* Post-anesthesia documentation

Avoid forcing complex anesthesia observations into generic note text.

---

# 49. REFERRALS

Support referrals:

* Internal
* External
* Incoming
* Outgoing

Record:

* Referring provider
* Receiving provider
* Specialty
* Reason
* Urgency
* Diagnosis
* Supporting records
* Status
* Outcome

---

# 50. CONSULTATIONS

Consultations shall support:

* Request
* Clinical question
* Priority
* Requested specialty
* Consultant
* Response
* Recommendations
* Follow-up
* Status

Link consultation documentation directly into the patient timeline.

---

# 51. DISCHARGE

Provide complete discharge documentation.

Include:

* Admission reason
* Important history
* Hospital course
* Significant findings
* Final diagnoses
* Procedures
* Operations
* Consultations
* Discharge medications
* Medication changes
* Follow-up
* Pending results
* Warning symptoms
* Patient instructions
* Destination
* Discharge condition
* Responsible physician

The discharge summary must become part of the permanent record.

---

# 52. AGAINST-MEDICAL-ADVICE / SPECIAL DISCHARGE STATES

Where institution policy allows, support:

* Left against medical advice
* Absconded
* Transfer to another facility
* Death
* Routine discharge
* Other disposition

Require appropriate reason/documentation.

---

# 53. IMMUNIZATION RECORD

Support:

* Vaccine
* Date
* Dose
* Series
* Manufacturer
* Lot
* Route
* Site
* Administering provider
* Facility
* Historical/external source
* Refusal
* Contraindication

---

# 54. CLINICAL ASSESSMENTS

Provide structured support for validated clinical assessments.

Examples may include:

* Glasgow Coma Scale
* Fall risk
* Pain scales
* Pressure injury risk
* Nutritional screening
* Functional status
* Mental-health screening
* Pediatric assessments

Store individual inputs, not only the final calculated score.

Store:

* Assessment type
* Instrument version
* Input values
* Calculated result
* Interpretation
* Author
* Time

---

# 55. CLINICAL DOCUMENTS AND PATIENT FILES

The EMR MUST support a complete patient medical file containing structured records and associated clinical assets.

The patient record must support, without limitation:

* Medical images
* X-rays
* CT studies
* MRI studies
* Ultrasound studies
* Radiology reports
* Laboratory results
* Laboratory reports
* Pathology reports
* Previous operation records
* Operative reports
* Procedure reports
* Prescriptions
* Medication records
* External medical reports
* Referral documents
* Consultation documents
* Discharge summaries
* Scanned paper records
* Consent documents
* Clinical photographs
* Wound photographs
* ECG documents
* PDF reports
* Office documents where permitted
* Other clinically relevant files

---

# 56. CLINICAL ASSET METADATA

Every patient clinical file/asset must carry metadata such as:

* Patient
* Encounter
* Clinical category
* Document type
* File type
* File size
* Date of document
* Upload date
* Author
* Source facility
* Source provider
* Department
* Description
* Confidentiality level
* Related diagnosis
* Related procedure
* Related order
* Related study
* Verification status
* Storage reference
* Checksum where appropriate

Do not create an unstructured "attachments dump."

---

# 57. STORAGE ABSTRACTION

Do not tightly couple clinical domain entities to a specific storage implementation.

Use an abstraction that allows clinical metadata to remain stable if the underlying enterprise storage system changes later.

The EMR should store appropriate clinical references and metadata while file bytes are managed according to the approved storage strategy.

Large medical objects should not automatically be stored as database BLOBs without deliberate architectural review.

---

# 58. FILE SECURITY

Implement:

* Authorization before access
* Authorization before download
* Authorization before preview
* MIME validation
* Extension validation
* File-size restrictions
* Malware scanning integration readiness
* Content integrity
* Secure URLs
* Expiring access where applicable
* Audit access
* Encryption according to platform policy

Never expose storage locations directly to clients if avoidable.

---

# 59. CONSENT MANAGEMENT

Support clinical consent records.

Possible consent categories:

* General treatment
* Procedure consent
* Surgery consent
* Anesthesia consent
* Data sharing
* Research
* Photography
* Telemedicine
* Other institutional consents

Record:

* Consent type
* Version
* Patient/representative
* Date/time
* Witness
* Clinician
* Status
* Revocation
* Related procedure/encounter
* Signed artifact

---

# 60. ADVANCE DIRECTIVES / CODE STATUS

Where applicable support:

* Code status
* Advance directives
* Healthcare proxy
* Relevant legal documents

Visibility and permissions must follow organizational and jurisdictional rules.

---

# 61. CLINICAL ALERT SYSTEM

Alerts must support:

* Alert type
* Severity
* Patient
* Clinical context
* Source
* Message
* Recommendation
* Trigger
* Created time
* Expiration
* Acknowledgement
* Override
* Override reason

Avoid alert fatigue.

Not every notification should be critical.

---

# 62. CLINICAL DECISION SUPPORT

Build a configurable Clinical Decision Support framework.

Potential rules:

* Allergy warning
* Critical lab
* Missing required monitoring
* Duplicate order
* Medication safety
* Abnormal trend
* Preventive care reminder
* Follow-up overdue
* Clinical deterioration indicator

Decision support must preserve:

* Rule identifier
* Rule version
* Inputs
* Output
* Timestamp
* User response

No hidden clinical automation.

---

# 63. CLINICAL TASKS

Support clinical work items.

Examples:

* Review result
* Complete assessment
* Reassess pain
* Review consultation
* Follow up critical result
* Complete discharge document
* Sign note

Track:

* Owner
* Team
* Priority
* Due date
* Status
* Completion
* Related patient
* Related encounter
* Related record

---

# 64. CLINICAL COMMUNICATION

Provide architecture for safe patient-context communication where required.

Possible categories:

* Care-team message
* Clinical handoff
* Result notification
* Consultation communication

Clinical communications affecting treatment must not exist only as disposable chat messages.

Important information should be promotable into the clinical record.

---

# 65. SPECIALTY SUPPORT

The platform must be extensible for specialty-specific workflows without cloning the entire Patient Chart.

Consider structured extension support for:

* Internal Medicine
* Cardiology
* Orthopedics
* Neurology
* Neurosurgery
* Gastroenterology
* Hepatology
* Nephrology
* Urology
* Pulmonology
* Endocrinology
* Rheumatology
* Dermatology
* ENT
* Ophthalmology
* Pediatrics
* Neonatology
* Obstetrics
* Gynecology
* Oncology
* Hematology
* Infectious Disease
* Psychiatry
* Rehabilitation
* Physiotherapy
* General Surgery
* Other surgical specialties

Use common clinical entities whenever possible.

Do not create isolated patient records per specialty.

---

# 66. ORTHOPEDIC EXTENSIONS

Because anatomical mapping is important, ensure readiness for orthopedic documentation such as:

* Joint
* Side
* Injury
* Fracture
* Ligament
* Tendon
* Range of motion
* Pain
* Stability
* Deformity
* Imaging
* Surgery
* Implant
* Rehabilitation progress

---

# 67. OBSTETRIC / GYNECOLOGIC EXTENSIONS

Architecture should support when required:

* Pregnancy
* Gravidity/parity
* Estimated due date
* Antenatal history
* Fetal observations
* Delivery history
* Postpartum follow-up
* Gynecologic history

Pregnancy data must not be forced into ordinary generic encounter fields.

---

# 68. PEDIATRIC EXTENSIONS

Support:

* Age-sensitive reference values
* Weight-based observations
* Growth
* Development
* Pediatric medication considerations
* Guardian information references
* Immunizations

---

# 69. ONCOLOGY EXTENSIONS

Design extension points for:

* Cancer diagnosis
* Primary site
* Histology
* Stage
* Tumor markers
* Treatment plan
* Chemotherapy references
* Radiation references
* Surgery
* Response
* Follow-up

Do not attempt to invent oncology protocol logic without trusted clinical governance.

---

# 70. CHRONIC DISEASE MANAGEMENT

Support longitudinal tracking of chronic disease.

Examples:

* Diabetes
* Hypertension
* Heart failure
* COPD
* Chronic kidney disease
* Chronic liver disease

Show:

* Clinical indicators
* Medication changes
* Laboratory trends
* Complications
* Follow-ups
* Goals
* Progress

---

# 71. CLINICAL TERMINOLOGY STRATEGY

Never use uncontrolled free-text strings as the only representation of key clinical concepts.

Support terminology services.

Target compatibility with:

* SNOMED CT for detailed clinical terminology where licensing permits
* ICD-11 for disease classification/reporting
* ICD-10 compatibility when required by local organizations
* LOINC for laboratory and clinical observations
* UCUM for units
* DICOM terminology for imaging
* Medication terminologies appropriate to jurisdiction
* Procedure terminology appropriate to jurisdiction

Store terminology metadata:

* System
* Code
* Display
* Version
* Local display
* Mapping where appropriate

---

# 72. TERMINOLOGY VERSIONING

Never assume code systems remain static.

Store terminology version where necessary.

Provide migration/update strategies.

Historical records must preserve the terminology used at the time.

Do not silently remap historical clinical meaning.

---

# 73. INTEROPERABILITY

The EMR shall be designed for standards-based interoperability.

The architecture should support current and future interoperability through:

* REST APIs
* HL7 FHIR
* HL7 v2 where legacy systems require it
* DICOM
* DICOMweb
* Standard clinical terminology

FHIR integration must use explicit versioning.

Do not assume all external organizations use the same FHIR release.

---

# 74. FHIR READINESS

Design mappings for appropriate resources such as:

* Patient
* Encounter
* Practitioner
* Organization
* Location
* Condition
* Observation
* AllergyIntolerance
* Medication
* MedicationRequest
* MedicationAdministration
* Procedure
* DiagnosticReport
* ImagingStudy
* ServiceRequest
* CarePlan
* CareTeam
* DocumentReference
* Composition
* Consent
* Immunization
* Questionnaire
* QuestionnaireResponse
* Task
* Communication
* Appointment where relevant

Do not expose internal entities directly as FHIR simply by renaming them.

Create deliberate mapping/adaptation.

---

# 75. FHIR VERSION STRATEGY

Treat interoperability versions as adapters.

Maintain internal clinical domain stability.

Use version-specific profiles and translators where necessary.

Do not make the entire internal clinical domain dependent on one external specification release.

---

# 76. LEGACY HL7

Allow future interfaces with laboratory, radiology, device, or legacy hospital systems using relevant HL7 v2 workflows.

Potential message families may include:

* ADT
* ORM
* ORU

Only implement actual message types when integration requirements are known.

---

# 77. DICOM

Medical imaging architecture must respect the DICOM model where relevant.

Preserve:

* Study identifiers
* Series identifiers
* Instance identifiers
* Modality
* Patient linkage

Do not duplicate PACS functions unnecessarily.

---

# 78. PATIENT IDENTITY SAFETY

Clinical records must always use stable patient identifiers.

Provide safe handling for:

* Duplicate patients
* Patient merge
* Patient unmerge
* Incorrect patient association
* External identifiers

Merging patient identity must not simply change one ID without preserving audit and historical provenance.

Patient merge/unmerge is a high-risk operation.

---

# 79. ENCOUNTER MODEL

Every clinically meaningful interaction should be associated with an encounter when applicable.

Encounter types may include:

* Outpatient
* Emergency
* Inpatient
* Observation
* Day surgery
* Telemedicine
* Home care
* Other configurable types

Record:

* Start
* End
* Status
* Facility
* Department
* Service
* Provider
* Location
* Reason
* Patient class

---

# 80. CLINICAL PROVENANCE

The system must clearly distinguish:

* Clinician-entered data
* Imported data
* Device-generated data
* External facility data
* Patient-reported data
* System-derived data
* AI-assisted data

Never obscure source provenance.

---

# 81. DATA CORRECTION AND ENTERED-IN-ERROR

Medical records require special correction semantics.

Support controlled workflows for:

* Amendment
* Correction
* Entered in error
* Retraction when legally permitted

Do not physically remove legitimate historical records simply because they are incorrect.

Record:

* Original
* Corrected value
* Reason
* User
* Time

---

# 82. DIGITAL SIGNATURE / ATTESTATION

Clinical records requiring attestation shall support:

* Author
* Signer
* Signature timestamp
* Signer role
* Document version
* Signature integrity

Cosignature may be required for certain roles.

Support configurable signing policies.

---

# 83. ROLE-BASED CLINICAL ACCESS

Access must support granular authorization.

Examples:

* Physician
* Consultant
* Nurse
* Pharmacist
* Radiologist
* Laboratory clinician
* Therapist
* Medical records officer
* Administrator
* Trainee
* Auditor

Authorization may depend on:

* Role
* Department
* Facility
* Patient relationship
* Encounter
* Clinical context
* Data sensitivity

---

# 84. BREAK-GLASS ACCESS

Provide architecture for emergency override of restricted clinical access.

Break-glass must require:

* Explicit action
* Reason
* Strong audit
* Timestamp
* User
* Patient
* Potential notification/review

Never implement break-glass as a hidden admin bypass.

---

# 85. SENSITIVE RECORD SEGMENTATION

The system must support future rules for particularly sensitive medical information.

Examples can vary by jurisdiction.

Architecture should allow:

* Record classification
* Confidentiality level
* Restricted access
* Additional audit

Do not hard-code one country's rules.

---

# 86. AUDIT TRAIL

Clinical audit logs must be immutable or tamper-evident according to system architecture.

Audit events should include:

* Login-related clinical access where appropriate
* Patient chart viewed
* Sensitive chart accessed
* Record created
* Record modified
* Record signed
* Record amended
* Record deleted/entered in error
* File viewed
* File downloaded
* Patient merge
* Export
* Break-glass
* Permission-sensitive action

Track:

* User
* Action
* Time
* Patient
* Entity
* Record
* Facility
* Device/session context where appropriate

---

# 87. PRIVACY

Use privacy-by-design.

Apply:

* Minimum necessary access
* Purpose-aware authorization where required
* Confidentiality
* Data minimization
* Controlled exports
* Auditability

Exact legal compliance must be configurable according to deployment jurisdiction.

---

# 88. SECURITY

At minimum evaluate:

* TLS
* Encryption at rest
* Secure secrets
* Key rotation
* Principle of least privilege
* CSRF protections where relevant
* XSS prevention
* SQL injection protection
* Server-side validation
* API authorization
* Rate limiting
* File security
* Secure headers
* Dependency vulnerability management

Never trust client-side authorization.

---

# 89. API DESIGN

Follow existing platform API conventions.

Requirements:

* Explicit resource boundaries
* Consistent status codes
* Consistent errors
* Validation
* Authorization
* Pagination
* Filtering
* Sorting
* Versioning
* Idempotency where appropriate
* Concurrency protection

Avoid exposing database entities directly.

Use explicit request/response contracts.

---

# 90. CQRS RULES

If the existing backend uses CQRS:

Commands mutate state.

Queries retrieve state.

Each command must enforce:

* Authorization
* Validation
* Business rules
* Transaction rules
* Audit/provenance

Avoid building enormous handlers.

---

# 91. DOMAIN EVENTS

Use domain events deliberately when meaningful.

Examples:

* ClinicalNoteSigned
* CriticalLabResultReceived
* DiagnosisConfirmed
* AllergyRecorded
* PatientDischarged
* FollowUpCreated
* ImagingReportFinalized

Do not use events merely to add architectural complexity.

Events must be versionable.

---

# 92. CONCURRENCY

Healthcare records may be edited by multiple clinicians.

Implement appropriate concurrency control.

Prevent silent last-write-wins loss of clinical information.

Use mechanisms such as optimistic concurrency where appropriate.

On conflict:

* Inform user.
* Preserve both states.
* Never silently discard another clinician's work.

---

# 93. TRANSACTIONS

Identify clinical operations requiring atomic transaction behavior.

Examples:

* Signing a record
* Finalizing a note
* Completing an encounter
* Recording an amendment
* Updating a critical clinical state

Avoid enormous distributed transactions.

---

# 94. DATABASE DESIGN

Clinical entities require proper normalized domain design.

Use indexes based on actual query patterns.

Likely high-value indexes include combinations involving:

* PatientId
* EncounterId
* ClinicalDate
* Status
* Facility
* Provider
* Code

Do not index every column automatically.

Evaluate query plans.

---

# 95. TIME HANDLING

Clinical timestamps are safety-critical.

Store timestamps using a consistent strategy.

Preserve timezone context where necessary.

Distinguish:

* Event time
* Recorded time
* Result time
* Signed time
* Imported time

Do not treat all timestamps as equivalent.

---

# 96. LOCALIZATION

The EMR shall support internationalization.

Architecture must support:

* Multiple languages
* Localized labels
* Localized clinical display names
* RTL interfaces where required
* Local date/time formatting
* Local measurement display
* Local coding requirements

Clinical codes must remain stable independent of displayed language.

---

# 97. SEARCH

Provide fast patient-chart clinical search.

Searchable areas may include:

* Diagnoses
* Notes
* Procedures
* Laboratory tests
* Imaging
* Medications
* Documents
* Encounters

Respect authorization in search results.

Do not leak restricted data through search indexes.

---

# 98. PATIENT CHART PERFORMANCE

Patient charts may contain years of medical data.

Do NOT load everything simultaneously.

Use:

* Summary endpoints
* Lazy tabs
* Pagination
* Date ranges
* Indexed queries
* Caching where safe
* Asynchronous loading
* Progressive rendering

Opening the chart must not query tens of thousands of rows without limits.

---

# 99. CACHING

Clinical caching requires caution.

Never allow stale data to conceal critical changes.

Categorize data by acceptable cache duration.

Critical patient safety information should use appropriate freshness guarantees.

---

# 100. AVAILABILITY AND RESILIENCE

Design for hospital environments where system availability is critical.

Evaluate:

* Retry policies
* Circuit breakers
* Database resilience
* Graceful degradation
* Dependency failure
* Storage failure
* Integration failure

An external integration failure should not unnecessarily destroy the clinician's ability to document care.

---

# 101. DOWNTIME READINESS

Plan future downtime workflows.

Examples:

* Read-only patient summary availability
* Downtime documentation procedure
* Data reconciliation after restoration

Do not implement unsafe offline editing without conflict and identity design.

---

# 102. OBSERVABILITY

Implement structured observability.

Include:

* Structured logs
* Metrics
* Tracing
* Correlation IDs
* Error monitoring
* Performance metrics
* Integration metrics

Never log sensitive clinical data unnecessarily.

---

# 103. CLINICAL ANALYTICS

Operational databases should remain optimized for clinical care.

Design export/reporting architecture for:

* Disease prevalence
* Patient outcomes
* Readmission
* Length of stay
* Clinical quality
* Follow-up compliance
* Laboratory trends
* Encounter activity
* Clinical workload

Avoid running uncontrolled analytical scans against high-volume production clinical tables.

---

# 104. REPORTING

Provide controlled clinical reports such as:

* Patient medical summary
* Encounter summary
* Diagnosis history
* Medication history
* Operation history
* Laboratory history
* Imaging history
* Follow-up report
* Discharge summary

Exports must respect authorization and audit policy.

---

# 105. PRINTING

Medical documents may require printable versions.

Printed documents should support:

* Facility identity
* Patient identity
* MRN
* Document title
* Provider
* Date
* Signature
* Page numbering
* Document identifier
* Confidentiality indication where required

---

# 106. CLINICAL AI READINESS

The architecture should be ready for optional future AI-assisted capabilities.

Potential capabilities:

* Clinical summarization
* Timeline summarization
* Draft note assistance
* Speech-to-note
* Coding suggestions
* Similar record discovery
* Abnormal trend detection

AI functionality must NEVER:

* Silently modify signed records
* Create hidden diagnoses
* Automatically prescribe medication
* Automatically create irreversible clinical orders without proper workflow
* Misrepresent AI-generated content as clinician-authored content

All AI-assisted content must preserve provenance.

Require human review where clinically significant.

---

# 107. FRONTEND ENGINEERING

Follow the existing frontend architecture and component standards.

Do not introduce a different frontend framework simply for the EMR.

Build reusable clinical components such as:

* PatientHeader
* ClinicalAlertBanner
* Timeline
* VitalTrend
* ProblemList
* MedicationList
* ResultTable
* AnatomicalMap
* DocumentViewer
* ClinicalNoteEditor
* ClinicalFormRenderer
* ClinicalCodeSelector

Avoid duplicated UI logic across specialties.

---

# 108. UX REQUIREMENTS

The EMR is used under time pressure.

Prioritize:

* Speed
* Clarity
* Minimal unnecessary clicks
* Strong patient context
* Keyboard efficiency
* Consistent terminology
* Clear warnings
* Safe defaults
* Dense but readable clinical information

Do not prioritize decorative animation over clinical usability.

---

# 109. ACCESSIBILITY

Support appropriate accessibility practices:

* Keyboard navigation
* Focus visibility
* Screen-reader semantics
* Contrast
* Scalable text
* Non-color-only status indicators

Critical alerts must not depend only on color.

---

# 110. VALIDATION

Implement validation at multiple layers.

## UI Validation

Improves usability.

## API Validation

Mandatory.

## Domain Validation

Enforces clinical/business invariants.

Never trust UI validation alone.

---

# 111. AUTOMATED TESTING

The EMR requires significant automated testing.

At minimum:

## Unit Tests

Business rules and domain logic.

## Integration Tests

Database and infrastructure interactions.

## API Tests

Endpoint behavior.

## Authorization Tests

Ensure roles cannot access prohibited information.

## Workflow Tests

Simulate clinical journeys.

## Concurrency Tests

Multiple clinicians editing.

## Performance Tests

Large patient charts.

## Security Tests

Sensitive APIs and attachments.

---

# 112. CLINICAL WORKFLOW TEST SCENARIOS

Create realistic end-to-end scenarios.

Example 1:

Patient presents with knee pain.

1. Encounter created.
2. Knee selected on body map.
3. Right side selected.
4. Pain documented.
5. ACL injury suspected.
6. MRI ordered.
7. Imaging result returned.
8. ACL tear confirmed.
9. Diagnosis updated.
10. Surgery planned.
11. Operation documented.
12. Rehabilitation follow-up occurs.
13. Condition improves.
14. Timeline displays complete evolution.

Example 2:

Patient with chronic liver disease.

1. Cirrhosis recorded.
2. Liver highlighted on anatomical map.
3. Laboratory monitoring performed.
4. Ultrasound performed.
5. Medication adjusted.
6. Hepatology review occurs.
7. Follow-up trend documented.
8. Progress visible longitudinally.

---

# 113. LARGE PATIENT TEST DATA

Test patients with:

* 10+ years of history
* Hundreds of encounters
* Thousands of observations
* Hundreds of laboratory results
* Many medical documents
* Multiple operations
* Multiple chronic conditions

Performance must remain acceptable.

---

# 114. SECURITY TESTING

Explicitly test:

* Cross-patient access
* Cross-facility access
* Unauthorized document download
* ID enumeration
* Hidden UI bypass
* Broken object-level authorization
* Break-glass auditing
* Clinical export permissions

---

# 115. DATA MIGRATION READINESS

Prepare import architecture for historical clinical information.

Imported data must preserve:

* Source
* Import time
* Original identifier
* Historical date
* Verification status

Do not pretend migrated data originated within the new EMR.

---

# 116. CONFIGURATION

Avoid hard-coding organizational behavior.

Where appropriate make configurable:

* Encounter types
* Clinical note templates
* Alert thresholds
* Clinical forms
* Departments
* Specialty tabs
* Required fields
* Follow-up rules
* Consent types
* Document categories

Configuration changes must be audited.

---

# 117. FEATURE FLAGS

Use feature flags when introducing major risky features.

Examples:

* Anatomical map
* AI assistance
* New clinical decision rules
* Experimental specialty workflow

Do not use feature flags as permanent architectural substitutes.

---

# 118. VERSIONING

Version:

* APIs
* Clinical templates
* Interoperability mappings
* Decision-support rules
* Terminology dependencies

Maintain backward compatibility according to platform policy.

---

# 119. DOCUMENTATION REQUIREMENTS

Every major domain must include technical documentation.

Document:

* Purpose
* Entities
* Relationships
* Business rules
* State transitions
* API endpoints
* Permissions
* Events
* External integrations
* Edge cases
* Tests

---

# 120. DATABASE DOCUMENTATION

Maintain:

* ERD
* Entity descriptions
* Important indexes
* Relationships
* Delete behavior
* Retention rules

Avoid undocumented hidden relationships.

---

# 121. API DOCUMENTATION

Maintain OpenAPI/Swagger or existing equivalent.

Document:

* Authentication
* Authorization
* Parameters
* Filters
* Pagination
* Responses
* Errors
* Example payloads

---

# 122. ARCHITECTURE DECISION RECORDS

Create ADRs for major decisions such as:

* Clinical terminology model
* Body mapping strategy
* Medical image strategy
* File abstraction
* FHIR version strategy
* Clinical document versioning
* Patient merge strategy

---

# 123. DATA RETENTION

Clinical data retention must support organizational/legal policy.

Do not automatically permanently delete medical records using ordinary application deletion patterns.

Differentiate:

* Logical status
* Soft deletion where technically relevant
* Entered in error
* Retention
* Archival
* Legal hold
* Physical destruction when legally authorized

---

# 124. CLINICAL DATA EXPORT

Provide controlled export architecture.

Potential formats:

* Structured API
* FHIR
* Clinical documents
* PDF
* Other approved formats

Exports require:

* Authorization
* Audit
* Patient scope
* Date scope
* Purpose where required

---

# 125. DATA QUALITY

Implement controls for:

* Missing information
* Invalid dates
* Invalid units
* Duplicate entries
* Impossible ranges
* Incorrect patient associations
* Unverified external data

Use warnings thoughtfully.

---

# 126. MASTER EXECUTION STRATEGY

The agent MUST NOT implement all preceding requirements simultaneously.

Use the following controlled phases.

---

# PHASE 0 — EXISTING SYSTEM DISCOVERY

## Objective

Understand the current project before modifying it.

## Required Work

Inspect:

* Solution structure
* Backend architecture
* Database
* Existing entities
* Existing patient model
* Existing encounter model
* Authentication
* Authorization
* Auditing
* Shared abstractions
* API conventions
* Frontend structure
* Existing medical functionality

## Deliverable

Produce:

1. Existing Architecture Assessment
2. Reusable Components List
3. Missing Foundations List
4. Conflicts/Risks
5. Proposed EMR Architecture

## Gate

DO NOT begin implementation until the architecture has been understood.

---

# PHASE 1 — EMR DOMAIN BLUEPRINT

Design the bounded contexts and entity relationships.

Produce:

* Domain map
* Entity map
* ERD
* Aggregate boundaries
* Command/query map
* Permission map
* Clinical record ownership model

No major coding before this blueprint is coherent.

---

# PHASE 2 — PATIENT CLINICAL FOUNDATION

Implement foundational clinical concepts:

* PatientChart abstraction
* Encounters
* Clinical provenance
* Problems
* Diagnoses
* Medical history
* Clinical timeline event model

Validate longitudinal relationships.

---

# PHASE 3 — PATIENT CHART UI

Implement:

* Header
* Overview
* Tabs
* Summary APIs
* Lazy loading
* Timeline

Gate:

A patient with realistic historical data must be usable without performance failure.

---

# PHASE 4 — ANATOMICAL BODY MAPPING

Implement:

* Anatomical terminology
* Region hierarchy
* Laterality
* Anatomical finding entity
* Visual annotations
* Body-map UI
* Finding timeline

Gate:

Structured clinical meaning must survive independently from visual coordinates.

---

# PHASE 5 — CLINICAL DOCUMENTATION

Implement:

* Clinical notes
* Documentation types
* Template engine
* Draft/sign/amend workflow
* Signatures
* Versioning

Gate:

Signed clinical records cannot be silently overwritten.

---

# PHASE 6 — ALLERGIES, VITALS AND ASSESSMENTS

Implement:

* Allergies
* Adverse reactions
* Vitals
* Trends
* Assessments
* Clinical warning integration

---

# PHASE 7 — ORDERS AND RESULTS

Implement clinical order architecture.

Then:

* Laboratory result viewing
* Critical results
* Radiology
* Imaging references
* Pathology

Do not build unnecessary LIS/PACS internals.

---

# PHASE 8 — MEDICATIONS

Implement:

* Medication history
* Prescribing records
* Reconciliation
* Safety hooks
* Medication-related alerts

Do not fabricate a drug knowledge base.

---

# PHASE 9 — NURSING

Implement:

* Nursing assessments
* Notes
* Care plans
* Intake/output
* Wounds
* Clinical tasks
* Shift-related documentation

---

# PHASE 10 — OUTPATIENT COMPLETE WORKFLOW

Validate complete clinic journey from encounter start through follow-up.

---

# PHASE 11 — INPATIENT WORKFLOW

Implement:

* Admission clinical flow
* Daily documentation
* Rounds
* Transfers
* Care plans
* Discharge

---

# PHASE 12 — EMERGENCY WORKFLOW

Implement:

* Arrival
* Triage
* Emergency documentation
* Emergency orders
* Disposition

---

# PHASE 13 — SURGERY AND PROCEDURES

Implement:

* Procedure documentation
* Surgical history
* Operative notes
* Perioperative extension points

---

# PHASE 14 — REFERRALS / CONSULTATIONS / FOLLOW-UP

Implement complete longitudinal continuity-of-care workflows.

---

# PHASE 15 — DOCUMENTS AND CLINICAL ASSETS

Implement:

* Medical document metadata
* Attachments
* Medical images
* External records
* Secure access
* Storage abstraction

---

# PHASE 16 — SPECIALTY EXTENSIONS

Build reusable specialty extensions.

Do not copy the entire EMR for each department.

---

# PHASE 17 — CLINICAL DECISION SUPPORT

Only after the underlying clinical data is trustworthy.

Implement:

* Rule engine
* Alert severity
* Acknowledgement
* Override
* Clinical provenance

---

# PHASE 18 — INTEROPERABILITY

Implement required adapters for:

* FHIR
* HL7
* DICOM
* Terminology

based on actual integration priorities.

---

# PHASE 19 — SECURITY HARDENING

Perform:

* Permission review
* Record-level authorization tests
* File security
* Break-glass verification
* Audit verification
* Sensitive data review

---

# PHASE 20 — PERFORMANCE ENGINEERING

Benchmark:

* Patient chart load
* Timeline
* Lab history
* Imaging history
* Search
* Concurrent users

Fix bottlenecks based on evidence.

---

# PHASE 21 — END-TO-END CLINICAL TESTING

Create realistic patient journeys.

Test:

* Outpatient
* Emergency
* Inpatient
* Surgery
* Follow-up
* Chronic disease
* Complex medical history

---

# PHASE 22 — PRODUCTION READINESS

Review:

* Security
* Reliability
* Observability
* Backups
* Deployment
* Migration
* Documentation
* Operational procedures
* Disaster scenarios

---

# 127. STANDARD EXECUTION LOOP FOR EVERY PHASE

For every phase the agent shall use this workflow:

## Step 1 — Inspect

Review existing relevant implementation.

## Step 2 — Analyze

Identify what exists and what is missing.

## Step 3 — Design

Define:

* Entities
* APIs
* Permissions
* Business rules
* UI
* Tests

## Step 4 — Implement

Build production-ready implementation.

## Step 5 — Test

Run:

* Build
* Unit tests
* Integration tests
* Relevant workflow tests

## Step 6 — Review

Inspect:

* Security
* Performance
* Edge cases
* Data integrity

## Step 7 — Document

Update implementation documentation.

## Step 8 — Gate

Confirm Definition of Done.

Only then proceed.

---

# 128. DEFINITION OF DONE FOR EACH FEATURE

A feature is NOT complete merely because the UI appears.

A feature is complete only when applicable items are satisfied:

* Domain entity complete
* Database migration complete
* Validation complete
* Business rules complete
* Command/query complete
* API complete
* Authorization complete
* Audit complete
* UI complete
* Loading states complete
* Error states complete
* Localization complete
* Tests complete
* Documentation complete
* Security reviewed
* Performance reviewed
* Edge cases handled

---

# 129. FORBIDDEN IMPLEMENTATION BEHAVIOR

The agent MUST NOT:

* Generate placeholder TODO implementations and call them complete.
* Fake integration responses.
* Hard-code patient IDs.
* Hard-code provider IDs.
* Hard-code facility IDs.
* Hard-code diagnosis lists.
* Hard-code medication lists.
* Trust client authorization.
* Delete clinical history to represent updates.
* Overwrite signed medical records.
* Load entire patient databases into memory.
* Store clinical meaning only as UI coordinates.
* Build every clinical field as free text.
* Create duplicate architecture foundations.
* Add packages without need.
* Introduce breaking infrastructure silently.
* Fabricate clinical rules.
* Fabricate drug interactions.
* Fabricate medical coding standards.
* Fabricate clinical ranges.
* Ignore concurrency.
* Ignore audit.
* Ignore permissions.
* Ignore performance.
* Ignore migration impact.

---

# 130. REQUIRED EDGE-CASE REVIEW

For every clinical feature ask:

* What happens if the patient has no data?
* What happens if there are thousands of records?
* What happens if two clinicians edit simultaneously?
* What happens if a provider enters incorrect information?
* What happens after signing?
* What happens if external data is corrected?
* What happens when an encounter is cancelled?
* What happens when a patient is merged?
* What happens if an integration is unavailable?
* What happens if a document cannot be loaded?
* What happens if permissions change?
* What happens if terminology changes?

---

# 131. CLINICAL SAFETY REVIEW

Before production approval evaluate:

* Wrong-patient risk
* Missed allergy risk
* Missed critical result risk
* Incorrect medication risk
* Duplicate-order risk
* Incorrect-unit risk
* Stale-data risk
* Unsigned-note risk
* Incorrect amendment risk
* Alert-fatigue risk
* Unauthorized-access risk

Document mitigations.

---

# 132. INTEROPERABILITY REFERENCE BASELINE

At implementation time, verify current official specifications before selecting exact versions.

As of the current architecture baseline, evaluate compatibility with modern releases of:

* HL7 FHIR
* HL7 Terminology
* HL7 v2
* DICOM / DICOMweb
* ICD-11
* SNOMED CT
* LOINC
* UCUM

Do not couple the internal EMR model directly to a temporary draft external standard.

---

# 133. COMPLIANCE STRATEGY

The platform must be capable of meeting applicable healthcare privacy, security, medical-record, retention, consent, and interoperability requirements.

Exact requirements depend on deployment jurisdiction.

Therefore:

1. Identify target jurisdiction.
2. Identify Ministry/health authority requirements.
3. Identify privacy law.
4. Identify record retention requirements.
5. Identify electronic signature requirements.
6. Identify medical record access rules.
7. Identify data residency requirements.
8. Identify breach-reporting requirements.
9. Map requirements to technical controls.
10. Document unresolved compliance issues.

Do not falsely claim compliance merely because security features exist.

---

# 134. FUTURE-PROOFING

The EMR architecture must allow future addition of:

* Patient portal
* Mobile clinical apps
* Telemedicine
* Remote monitoring
* Wearables
* Medical devices
* Advanced clinical analytics
* AI clinical assistance
* Population health
* Research datasets
* National health information exchange

Do not implement these unless requested, but avoid architectural decisions that make them unnecessarily difficult.

---

# 135. FINAL ACCEPTANCE TARGET

The final EMR must allow the following scenario:

A clinician opens one patient.

Within the same Patient Clinical Chart, the clinician can understand:

* Who the patient is.
* The patient's important medical background.
* Current diseases.
* Previous diseases.
* Previous operations.
* Current medications.
* Previous medications.
* Allergies.
* Previous visits.
* Hospital admissions.
* Emergency visits.
* Follow-ups.
* Clinical progression.
* Vital-sign trends.
* Laboratory history.
* Laboratory trends.
* Radiology history.
* X-rays and medical imaging.
* Imaging reports.
* Pathology.
* Procedures.
* Previous surgeries.
* Clinical notes.
* Nursing documentation.
* Referrals.
* Consultations.
* Discharge summaries.
* Medical documents.
* External medical records.
* Clinical alerts.
* Anatomical findings.

The clinician can then select a body location such as the right knee and determine:

* What problem occurred there.
* When it began.
* Whether the condition improved.
* What imaging was performed.
* What diagnosis was established.
* What procedure or surgery occurred.
* What happened during follow-up.

The same must work conceptually for an internal organ such as the liver, where the clinician can navigate from:

Liver finding
→ diagnosis
→ related laboratory values
→ ultrasound/CT/MRI
→ clinical notes
→ medications
→ procedures
→ follow-up progression.

This is the core definition of the desired longitudinal EMR.

---

# 136. FINAL AGENT DIRECTIVE

You are not building CRUD screens.

You are engineering a **mission-critical clinical information platform**.

Every design decision must be evaluated against:

1. Patient safety
2. Clinical correctness
3. Data integrity
4. Longitudinal history
5. Auditability
6. Security
7. Privacy
8. Usability
9. Performance
10. Reliability
11. Interoperability
12. Maintainability
13. Extensibility

Do not rush.

Do not silently reduce the scope.

Do not implement an entire phase without validating the previous one.

If the existing architecture conflicts with this specification:

1. Document the conflict.
2. Determine whether the current architecture or this requirement should change.
3. Explain the engineering impact.
4. Prefer compatibility with the shared HIS foundation where clinically and technically sound.
5. Never introduce a breaking architectural decision silently.

For every phase:

**Inspect → Understand → Design → Implement → Test → Validate → Document → Proceed.**

The final product must behave as a unified, longitudinal, clinically meaningful patient record capable of supporting real hospital workflows and future enterprise HIS integration.

# END OF MASTER EMR ENGINEERING SPECIFICATION
