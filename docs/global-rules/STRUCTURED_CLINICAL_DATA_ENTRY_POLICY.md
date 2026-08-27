# GLOBAL DEVELOPMENT RULE

Status: MANDATORY for all EMR (and, by principle, all HIS) development.
Received from the product owner on 2026-08-27. Apply verbatim.

================================================================================
STRUCTURED CLINICAL DATA ENTRY & FREE-TEXT RESTRICTION POLICY
================================================================================

GENERAL PRINCIPLE

The EMR MUST be designed as a structured-data-first clinical system.

Free-text input MUST NOT be used as the default method for capturing data that
can reasonably be represented using:

- Master data
- Reference tables
- Clinical dictionaries
- Standard terminologies
- Configurable lookup tables
- Auto-complete fields
- Dropdown selections
- Multi-select controls
- Radio options
- Boolean controls
- Numeric fields
- Date/time fields
- Structured clinical forms
- Repeating structured sections

Free-text fields should primarily be reserved for:

- Clinical notes
- Comments
- Additional remarks
- Narrative descriptions
- Exceptional information that cannot reasonably be represented structurally

The implementation team MUST actively avoid generic text inputs for clinical,
administrative, and operational information.


================================================================================
1. MASTER-DATA-FIRST RULE
================================================================================

Any field representing a reusable business or clinical concept MUST NOT normally
be stored as arbitrary text.

Examples include:

- Procedure type
- Surgery type
- Diagnosis
- Specialty
- Department
- Visit type
- Encounter type
- Admission type
- Discharge disposition
- Referral reason
- Consultation specialty
- Medication
- Route of administration
- Frequency
- Dosage unit
- Laboratory test
- Radiology study
- Anatomical site
- Wound type
- Allergy
- Allergy reaction
- Blood group
- Relationship
- Document type
- Consent type
- Device type
- Implant type
- Clinical note type
- Order type
- Procedure status
- Priority
- Reason codes
- Cancellation reasons
- Transfer reasons
- Discharge reasons

These values SHOULD be maintained in reference/master tables and selected
through controlled UI components.


================================================================================
2. EXAMPLE — SURGERY / PROCEDURE TYPE
================================================================================

INCORRECT IMPLEMENTATION:

Field:
Surgery Type

Control:
Free Text

User enters:

"Appendectomy"

Another user enters:

"Appendectomy Surgery"

Another user enters:

"Appendix Removal"

Another user enters:

"appendectomy"

This creates inconsistent data and makes reporting, integration, analytics,
billing and clinical decision support unreliable.


CORRECT IMPLEMENTATION:

Maintain a master entity such as:

ProcedureDefinition

Example fields:

- Id
- Code
- ArabicName
- EnglishName
- Description
- CategoryId
- SpecialtyId
- StandardTerminologyCode
- DefaultDuration
- RequiresAnesthesia
- RequiresOperatingRoom
- RequiresConsent
- IsSurgical
- IsActive
- EffectiveFrom
- EffectiveTo
- DisplayOrder
- Metadata

The clinical form should use:

Searchable Auto-Complete

instead of a free-text input.

Example:

User types:

"App..."

System suggests:

- Appendectomy
- Laparoscopic Appendectomy
- Open Appendectomy

The selected ProcedureDefinitionId is stored.

The system MUST NOT rely on storing only:

"Appendectomy"

as uncontrolled text.


================================================================================
3. AUTO-COMPLETE AS DEFAULT FOR LARGE REFERENCE DATA
================================================================================

Where a reference table contains a large number of values, use searchable
auto-complete rather than a large dropdown.

Examples:

- Diagnoses
- Procedures
- Surgeries
- Medications
- Laboratory tests
- Radiology studies
- Physicians
- Specialties
- Medical devices
- Anatomical locations

Auto-complete should support:

- Search while typing
- Arabic search
- English search
- Code search
- Synonym search where appropriate
- Keyboard navigation
- Pagination / server-side search
- Active records only by default
- Fast response
- Recently used values where useful
- Favorites where clinically useful


================================================================================
4. DROPDOWN RULE
================================================================================

Dropdowns should be used only when the available set is relatively small.

Examples:

- Gender
- Blood group
- Priority
- Severity
- Status
- Yes / No
- Admission type
- Encounter type
- Route category

Do NOT load thousands of diagnoses, medications or procedures into a normal
dropdown.


================================================================================
5. REFERENCE TABLE MANAGEMENT
================================================================================

Every configurable reference dataset should have an authorized administration
screen.

Authorized administrators must be able to:

- Add new values
- Edit values
- Activate values
- Deactivate values
- Configure Arabic name
- Configure English name
- Configure code
- Configure display order
- Configure category
- Configure effective dates
- Configure mappings
- Search records
- View usage where appropriate

Reference data should normally be deactivated rather than physically deleted
after it has been used by clinical records.


================================================================================
6. NEVER BREAK HISTORICAL DATA
================================================================================

If a ProcedureDefinition, DiagnosisDefinition, NoteType or other master record
is later renamed or deactivated, existing patient records MUST remain valid.

Example:

2026:
Procedure:
"Laparoscopic Appendectomy"

The procedure definition is renamed in 2028.

The historical patient record must continue to retain the correct clinical
reference and historical context.

Reference records used by historical clinical data MUST NOT be hard deleted.


================================================================================
7. STORE IDENTIFIERS, NOT DISPLAY TEXT AS THE RELATIONSHIP
================================================================================

Where a value originates from a reference table, the domain model should store
its identifier.

Example:

Correct:

ProcedureId = 142

Incorrect:

ProcedureName = "Appendectomy"

The display name can be resolved from the referenced entity.

Where regulatory or historical requirements require preserving the exact text
shown at the time of documentation, the system MAY additionally store a
snapshot.

Example:

ProcedureId = 142
ProcedureCodeSnapshot = "PROC-APP-001"
ProcedureNameSnapshot = "Laparoscopic Appendectomy"

However, the authoritative relationship remains ProcedureId.


================================================================================
8. CONTROLLED VOCABULARY
================================================================================

Clinical concepts should preferably use controlled vocabularies.

Where applicable, reference entities should be capable of storing:

- Internal code
- External standard code
- Coding system
- Coding-system version
- Arabic display name
- English display name
- Synonyms
- Effective date
- Retirement date

Examples of supported terminology integration may include:

- ICD
- SNOMED CT
- LOINC
- Medication terminology
- Locally governed hospital terminology

Do not hard-code clinical terminology directly in frontend source code.


================================================================================
9. DIAGNOSIS ENTRY
================================================================================

Diagnosis must use a searchable clinical terminology selector.

Do NOT provide only:

Diagnosis: [________________________]

Instead provide:

Diagnosis:
[ Search by diagnosis name or code... ]

The system should return structured results containing:

- Code
- Name
- Coding system
- Clinical status where relevant

Additional narrative can be entered separately:

Diagnosis Notes:
[ Free Text ]

Therefore:

Diagnosis = structured
Diagnosis Notes = free text


================================================================================
10. PROCEDURE ENTRY
================================================================================

Procedure:

Structured searchable lookup.

Additional procedure description:

Optional free text.

Example:

Procedure:
Laparoscopic Appendectomy

Additional Notes:
Extensive adhesions encountered during the procedure.

The procedure name is controlled data.

The notes remain narrative clinical documentation.


================================================================================
11. MEDICATION ENTRY
================================================================================

Medication MUST NOT be manually typed as arbitrary text under normal operation.

Use medication master data.

Structured fields should include:

- Medication
- Strength
- Dose
- Dose unit
- Route
- Frequency
- Duration
- Quantity
- Start date
- End date

Example:

Medication:
[ Amoxicillin 500 mg ]

Dose:
[ 500 ]

Unit:
[ mg ]

Route:
[ Oral ]

Frequency:
[ Every 8 hours ]

Instructions:
[ Free text if additional instructions are required ]


================================================================================
12. LABORATORY ORDERS
================================================================================

Lab test selection must use the laboratory catalog.

Do NOT allow:

Test Name:
[ User types anything ]

Instead:

Lab Test:
[ Search laboratory catalog... ]

The selected laboratory test must reference the LIS/Lab test definition.


================================================================================
13. RADIOLOGY ORDERS
================================================================================

Radiology studies should be selected from the radiology service catalog.

Structured fields may include:

- Study
- Modality
- Body region
- Laterality
- Priority
- Contrast requirement

Clinical indication may allow structured diagnosis/problem selection plus
additional narrative text.


================================================================================
14. ANATOMICAL LOCATION
================================================================================

Avoid uncontrolled location descriptions whenever possible.

Instead of:

Body Location:
"left lower side of stomach"

use structured information:

Body Region:
Abdomen

Sub-region:
Left Lower Quadrant

Laterality:
Left

An interactive anatomical body map should be used when appropriate.

Additional Description:
Free text


================================================================================
15. REASON CODES
================================================================================

Operational reasons MUST generally use configurable reason-code tables.

Examples:

- Order cancellation reason
- Medication not administered reason
- Appointment cancellation reason
- Discharge reason
- Transfer reason
- Procedure cancellation reason
- Record amendment reason
- Referral rejection reason

Example:

Cancellation Reason:
[ Patient refused ]

Additional Comments:
[ Optional free text ]


================================================================================
16. STATUS FIELDS
================================================================================

Statuses MUST NOT be free text.

Use explicit state machines / enumerated or configured values.

Example:

Draft
Active
Completed
Cancelled
EnteredInError

Do not allow users to type:

"done"
"finished"
"complete"
"completed"


================================================================================
17. YES / NO VALUES
================================================================================

Boolean information must use:

- Toggle
- Checkbox
- Yes / No
- Yes / No / Unknown where clinically required

Never use a text field for a Boolean clinical question.


================================================================================
18. NUMERIC INFORMATION
================================================================================

Numbers must be represented as numeric values.

Incorrect:

Weight:
"80 kilograms"

Correct:

Weight:
80

Unit:
kg

This allows:

- Validation
- Calculations
- Trending
- Reporting
- Clinical decision support


================================================================================
19. UNITS OF MEASURE
================================================================================

Units should use controlled unit definitions.

Examples:

kg
g
mg
mcg
mL
L
cm
mmHg
bpm
°C

Do not allow arbitrary unit strings where a controlled unit catalog can be used.


================================================================================
20. DATE AND TIME VALUES
================================================================================

Dates and times MUST use proper date/time controls and database types.

Never store clinically meaningful dates as free text.

Examples:

- Admission time
- Procedure time
- Medication start date
- Symptom onset
- Specimen collection time
- Discharge time


================================================================================
21. MULTI-SELECTION
================================================================================

Where multiple structured values are valid, use a multi-select or repeatable
structured collection.

Example:

Symptoms:

[x] Fever
[x] Cough
[x] Shortness of Breath

Additional Symptoms:
[ Optional free text ]

Do not require:

Symptoms:
"fever, cough, short breath..."


================================================================================
22. STRUCTURED + OTHER PATTERN
================================================================================

If the hospital requires flexibility, provide:

Controlled Options
+
Other

Example:

Referral Reason:

- Specialist Opinion
- Procedure
- Follow-up
- Diagnostic Evaluation
- Other

If Other is selected:

Other Reason Description:
[ Free Text ]

This pattern should be preferred over making the complete field unrestricted.


================================================================================
23. NOTES ARE NOT A SUBSTITUTE FOR STRUCTURED DATA
================================================================================

The existence of a Notes field MUST NOT be used as a shortcut for avoiding
domain modeling.

Incorrect:

Procedure:
[ Notes: user writes everything ]

Correct:

Procedure
Date
Provider
Site
Diagnosis
Outcome
Complication
Status

+

Procedure Notes


================================================================================
24. FREE TEXT SHOULD NEVER DRIVE CRITICAL BUSINESS LOGIC
================================================================================

Critical system behavior MUST NOT depend on parsing user-entered free text.

Incorrect:

if Notes contains "urgent"
    priority = urgent

Correct:

Priority = Urgent

Notes = optional explanation.

Structured fields control system behavior.


================================================================================
25. FREE TEXT SHOULD NEVER DRIVE FINANCIAL LOGIC
================================================================================

Billing must depend on structured identifiers.

Example:

ProcedureId
ServiceCode
Quantity

not:

ProcedureDescription = "Appendectomy"

This ensures reliable integration with the Billing Platform.


================================================================================
26. FREE TEXT SHOULD NEVER DRIVE WORKFLOW LOGIC
================================================================================

Workflow initiation and routing must depend on structured data.

Example:

RequestTypeId
DepartmentId
Severity
Amount
ProcedureId

not keywords extracted from comments.


================================================================================
27. FREE TEXT SHOULD NEVER DRIVE CLINICAL SAFETY RULES
================================================================================

Clinical decision-support systems must operate on structured clinical data.

Example:

Allergy:
Penicillin

not:

Notes:
"Patient says penicillin gives him a rash."

The narrative may remain as additional information, but the allergy itself must
also exist as a structured allergy record.


================================================================================
28. STRUCTURED FIELD + NOTES PATTERN
================================================================================

Use this pattern throughout the EMR:

Structured Clinical Value
+
Optional Notes

Examples:

Diagnosis
+
Diagnosis Notes

Procedure
+
Procedure Notes

Allergy
+
Reaction Notes

Medication
+
Medication Instructions

Referral Reason
+
Referral Notes

Discharge Disposition
+
Discharge Notes

Clinical Finding
+
Finding Notes


================================================================================
29. FRONTEND IMPLEMENTATION RULE
================================================================================

Frontend developers MUST NOT independently create free-text fields because they
are easier to implement.

Before implementing any text input, the developer must determine whether the
field represents:

A. Reusable reference/master data
B. Enumeration
C. Boolean
D. Numeric measurement
E. Date/time
F. Relation to another entity
G. Structured clinical information
H. Genuine narrative information

Only category H should normally use unrestricted free text.


================================================================================
30. BACKEND IMPLEMENTATION RULE
================================================================================

The backend data model must reinforce structured data entry.

Do not design entities such as:

Surgery
{
    string SurgeryType;
    string Surgeon;
    string Department;
    string Diagnosis;
}

Prefer:

Surgery
{
    Guid ProcedureDefinitionId;
    Guid SurgeonProviderId;
    Guid DepartmentId;
    Guid DiagnosisId;
}

Narrative information remains in dedicated fields such as:

OperativeFindings
ProcedureNotes
AdditionalComments


================================================================================
31. REFERENCE ENTITIES SHOULD NOT BE EMBEDDED AS ENUMS WHEN ADMINISTRATIVE
    CONFIGURATION IS EXPECTED
================================================================================

If the hospital must be able to add or modify values without redeploying the
application, use reference tables rather than source-code enums.

Example:

Do NOT hard-code:

ProcedureType.Appendectomy
ProcedureType.Cholecystectomy

Instead use:

ProcedureDefinition table.

Enums remain appropriate only for small, stable technical states where
administrative modification is neither required nor appropriate.


================================================================================
32. CONFIGURABLE MASTER DATA
================================================================================

Reference/master entities should generally include:

Id
Code
NameAr
NameEn
DescriptionAr
DescriptionEn
IsActive
DisplayOrder
EffectiveFrom
EffectiveTo
CreatedAt
CreatedBy
UpdatedAt
UpdatedBy

Additional domain-specific properties should be added as required.


================================================================================
33. HIERARCHICAL REFERENCE DATA
================================================================================

Reference data should support hierarchy where appropriate.

Example:

Procedure Category
    ↓
General Surgery
    ↓
Abdominal Surgery
    ↓
Appendectomy

Another example:

Anatomical Region
    ↓
Upper Limb
    ↓
Arm
    ↓
Forearm


================================================================================
34. REFERENCE DATA FILTERING
================================================================================

Auto-complete options should be context-aware.

Example:

If Specialty = Cardiology,

the Procedure field should prioritize/filter cardiology procedures where
appropriate.

If Radiology Modality = MRI,

the Study selector may filter MRI-compatible study definitions.

Context filtering should improve usability without destroying access to valid
clinical options.


================================================================================
35. INACTIVE VALUES
================================================================================

Inactive reference values:

- Must not normally appear for new records.
- Must remain resolvable for historical records.
- Must not break existing patient records.


================================================================================
36. DUPLICATE MASTER DATA PREVENTION
================================================================================

Administrative master-data screens should prevent accidental duplicates.

Example:

Appendectomy
appendectomy
APPENDECTOMY

should not become three independent procedure definitions without deliberate
administrative intent.

Use:

- Unique codes
- Normalized names
- Duplicate warnings
- Alias / synonym support


================================================================================
37. SYNONYMS
================================================================================

Clinical lookups should support synonyms when useful.

Example:

Reference record:

Official Name:
Myocardial Infarction

Synonyms:

- MI
- Heart Attack

Search for any synonym should return the same structured record.


================================================================================
38. BILINGUAL MASTER DATA
================================================================================

Hospital reference data must support Arabic and English.

Example:

Code:
PROC-0001

English:
Appendectomy

Arabic:
استئصال الزائدة الدودية

The same identifier must be used regardless of UI language.


================================================================================
39. SERVER-SIDE LOOKUP SEARCH
================================================================================

Large master datasets must use server-side searching.

Required capabilities:

- Pagination
- Search
- Filtering
- Sorting
- Active-status filtering

Do not download entire large terminology tables to the frontend.


================================================================================
40. REFERENCE DATA API
================================================================================

Reference-data APIs should return structured objects.

Example:

{
    "id": "...",
    "code": "PROC-0001",
    "nameEn": "Appendectomy",
    "nameAr": "استئصال الزائدة الدودية",
    "isActive": true
}

The UI displays the localized label but submits the identifier.


================================================================================
41. DATA QUALITY OBJECTIVE
================================================================================

This policy exists to guarantee that EMR data can reliably support:

- Clinical care
- Patient safety
- Search
- Reporting
- Analytics
- Billing
- Insurance
- Research
- Clinical decision support
- Interoperability
- FHIR mapping
- Audit
- AI-assisted clinical tools in the future


================================================================================
42. FINAL IMPLEMENTATION DIRECTIVE
================================================================================

THE DEFAULT EMR IMPLEMENTATION RULE IS:

DO NOT USE FREE TEXT WHEN THE VALUE CAN BE MODELED STRUCTURALLY.

Prefer:

Reference Data
Auto-Complete
Dropdown
Multi-Select
Checkbox
Radio Button
Numeric Control
Date/Time Control
Structured Clinical Form
Body Map
Clinical Terminology Selector

over unrestricted text input.

Free text should primarily exist for genuine narrative content such as:

- Notes
- Comments
- Clinical narrative
- Findings descriptions
- Additional instructions
- Exceptional explanations

A developer MUST NOT introduce a generic text field merely because creating a
proper reference entity, lookup, or structured model requires additional work.

The system must optimize for:

STRUCTURED DATA
+
CONTROLLED TERMINOLOGY
+
CONFIGURABILITY
+
DATA QUALITY
+
CLINICAL SAFETY

rather than implementation convenience.
================================================================================
