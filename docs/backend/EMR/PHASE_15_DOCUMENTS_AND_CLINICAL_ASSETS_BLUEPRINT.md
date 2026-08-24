# Phase 15 Blueprint — Documents and Clinical Assets

Source: Master spec PHASE 15 heading (medical document metadata, attachments, medical images,
external records, secure access, storage abstraction) plus the detailed sections it maps to:
§55 (Clinical Documents and Patient Files), §56 (Clinical Asset Metadata), §57 (Storage
Abstraction), §58 (File Security). Per Decision #15's lesson, read all four before designing.

## 1. Scope decisions

**Confirmed via research (no code written yet at that point): nothing in this codebase does file
storage at all.** No `IFileStorageService`-shaped interface anywhere in `Application/Common/
Interfaces`, no blob/S3/disk implementation in `Infrastructure`, no storage config, no NuGet
storage package, no `IFormFile`/multipart handling anywhere in the API layer, no upload UI or
multipart helper in the frontend `ApiClient`. This is a genuine from-scratch build, unlike every
phase since 10.

**§55's document-type list overlaps heavily with entities already built structurally — spec
itself warns against duplicating them.** Line 1442 of the master spec is explicit: *"Do not treat
an X-ray as an ordinary random attachment if medical imaging infrastructure is available."*
`ImagingStudy` (Phase 7) already covers X-ray/CT/MRI/Ultrasound + radiology reports.
`LaboratoryResult` (Phase 7) covers lab results/reports. `PathologyReport` (Phase 7) covers
pathology. `ClinicalNote` with `OperativeNote`/`ProcedureNote`/`DischargeSummary` (Phase 5) covers
those narrative types. `Referral`/`Consultation` (Phase 14) cover those documents structurally.
So the new `ClinicalDocument` entity's `DocumentType` enum only needs the categories with **no**
existing structured home: scanned paper records, consent documents, clinical/wound photographs,
external medical reports, office documents, generic PDF reports, other. This is the same
reuse-over-duplication discipline as every phase since 6 — the file-storage layer this phase adds
is genuinely new, but the *document catalog* mostly isn't.

**§56 lists both "Clinical category" and "Document type" as separate metadata fields — collapsed
into one `DocumentType` enum**, not two dimensions. Splitting them would mean two overlapping
classification axes nobody has a concrete need to query independently yet; matches the "don't add
fields beyond what's needed" discipline used throughout this build.

**"Related order"/"Related study" (§56) modeled as one generic polymorphic pair, not five nullable
FKs.** A document might relate to a `ClinicalOrder`, `ImagingStudy`, `LaboratoryResult`,
`PathologyReport`, or `ClinicalNote` — five different possible target tables. Rather than five
mostly-null FK columns, `RelatedEntityType` (string) + `RelatedEntityId` (Guid?) mirrors the
pattern `ClinicalTimelineEvent` already established for exactly this "could point at any of
several entity types" problem (`SourceEntityType`/`SourceEntityId`). "Related diagnosis" gets its
own direct `DiagnosisId` FK instead, matching `Referral.DiagnosisId`'s precedent — it's a single
well-known target type, a direct FK is cleaner there.

**Storage abstraction: a minimal `IFileStorageService` (Save + Read) backed by local disk**,
matching the exact shape of the existing `IEmailService`/`SmtpEmailService` pair (one small
interface in `Application/Common/Interfaces`, one concrete implementation + settings class in
`Infrastructure/Services`, DI-registered). No `Delete` method — nothing in this codebase ever
hard-deletes (soft-delete via `AuditableEntity.IsDeleted` is the universal convention), so a
storage-level delete isn't needed yet. This directly satisfies §57: swapping local disk for real
Azure Blob/S3 later touches only the one new implementation class, never `ClinicalDocument` or any
command/query.

**§58 File Security — honest mapping, not a checklist faked for compliance-theater:**

| §58 requirement | This phase's answer |
|---|---|
| Authorization before access/download/preview | Existing `[Authorize]` + `IRequirePermission` pipeline (`emr:documents:read/write`) — already how every other endpoint in this codebase enforces this |
| MIME validation, extension validation | Allowlist check in the upload validator (pdf, jpeg, png) |
| File-size restrictions | Max upload size enforced in the validator (25 MB) |
| Content integrity | SHA-256 checksum computed at upload, stored on the entity (§56's "Checksum where appropriate") |
| Malware scanning integration readiness | **Documented gap** — no AV engine available in this environment; same honesty as Phase 8's drug-interaction gap. `IFileStorageService` is the seam a real scanner would hook into later |
| Secure URLs, expiring access | **Documented gap tied to storage backend** — presigned/SAS-token URLs are a cloud-storage-provider feature; local disk has no equivalent. Becomes available for free once a real cloud `IFileStorageService` implementation is plugged in, which is exactly what the abstraction in §57 is for |
| Audit access (who viewed/downloaded what) | **Deliberately not built** — this is precisely the "chart-viewed/sensitive-chart-accessed" read-audit feature Decision #2a already scoped to Phase 19 Security Hardening. Building a one-off version here would duplicate that later work |
| Encryption according to platform policy | **Documented gap** — no specific platform policy exists to implement against; disk-level encryption is a deployment concern, not application code, for a local-disk backend |

## 2. Entity

### `ClinicalDocument` (`AuditableEntity`, schema `emr`)

```
PatientId            Guid (required)
EncounterId           Guid? (nullable -- some documents, e.g. an external report the patient
                      brings in, have no encounter context in this system)
DocumentType           enum: ScannedPaperRecord, ConsentDocument, ClinicalPhotograph,
                        WoundPhotograph, ExternalMedicalReport, OfficeDocument, PdfReport, Other
FileName                 string (required, original filename)
ContentType                string (required, e.g. "application/pdf")
FileSizeBytes                long (required)
Checksum                       string (required, SHA-256 hex)
StorageProvider                  string (required, e.g. "LocalDisk" -- which IFileStorageService
                                  implementation wrote it)
StorageKey                         string (required -- opaque reference IFileStorageService
                                    needs to read the bytes back; never exposed to clients)
DocumentDate                         DateOnly? (nullable -- when the document itself is dated,
                                      distinct from UploadedAt)
UploadedAt                            DateTimeOffset (required)
UploadedBy                             Guid (required, from ICurrentUserService)
SourceFacility                          string?
SourceProvider                           string?
Department                                string?
Description                                string?
ConfidentialityLevel                        enum: Normal, Sensitive, Restricted
DiagnosisId                                  Guid? (nullable FK to Diagnosis)
RelatedEntityType                             string? (nullable -- "ClinicalOrder"/"ImagingStudy"/
                                               "LaboratoryResult"/"PathologyReport"/"ClinicalNote")
RelatedEntityId                                Guid?
VerificationStatus                              enum: Unverified, Verified
```

No mutating methods beyond `Create` and `Verify(verifiedBy)` — a document, once uploaded, is
immutable content (re-uploading a corrected version is a new `ClinicalDocument` row, same
never-silently-rewrite principle as everywhere else in this build; no "replace file" method).

## 3. API shape

Upload is genuinely new ground for this codebase (no prior `IFormFile`/multipart pattern to
follow). Controller reads the uploaded file into a `Stream` and computes the checksum at the API
layer (keeping `Microsoft.AspNetCore.Http.IFormFile` out of the Application layer, same Clean
Architecture boundary as everywhere else), then the command receives a plain `Stream` + metadata.
`IFileStorageService.SaveAsync` is called *before* the DB insert — if the DB write then fails, the
result is an orphaned file (acceptable, no integrity risk); the reverse order would risk a DB row
referencing bytes that were never actually written.

`POST /emr/documents` (multipart/form-data) → upload. `GET /emr/documents/{id}/content` → stream
bytes back (download/preview). `GET /emr/documents/patient/{patientId}` → cursor-paginated list.
`PUT /emr/documents/{id}/verify` → mark verified.

## 4. Verification plan

Live walkthrough against the real API+Postgres+local disk: upload a real small file (a text/PDF
fixture) as a `ScannedPaperRecord` linked to a diagnosis, confirm the timeline shows it, download
it back via the content endpoint and confirm the bytes and checksum match what was uploaded, then
verify it. Clean up both the DB rows and the on-disk file afterward.
