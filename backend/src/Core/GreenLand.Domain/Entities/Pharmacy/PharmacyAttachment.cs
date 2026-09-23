using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What a pharmacy record can carry a document for (spec §44; HIS-092). A closed list rather than a
/// free string: an attachment whose owner type is a typo is an attachment nobody will ever find
/// again, and the six owners below are the ones §44 names.
/// </summary>
public enum PharmacyAttachmentOwner
{
    FormularyEntry = 1,
    CompoundingOrder = 2,
    ControlledRegisterEntry = 3,
    ControlledDestruction = 4,
    OutpatientPrescription = 5,
    CounselingRecord = 6,
    PharmaceuticalAcceptance = 7,

    /// <summary>
    /// A formulary committee meeting, for its minutes (HIS-117). The meeting itself is the shared
    /// <c>CommitteeMeeting</c> in HR; only the document is pharmacy’s, and it is classified
    /// <see cref="PharmacyAttachmentClassification.FormularyDecision"/>, which already says "a
    /// formulary committee’s decision, minutes or evidence review".
    /// </summary>
    CommitteeMeeting = 8,

    /// <summary>
    /// A governed patient leaflet's version, for the document itself (HIS-119). Classified
    /// <see cref="PharmacyAttachmentClassification.CounselingMaterial"/>, which already said "a
    /// leaflet or instruction sheet given to a patient".
    /// </summary>
    PatientLeafletVersion = 9,
}

/// <summary>
/// What kind of document this is (spec §44). The classification is what decides who may see it —
/// a destruction certificate and a counselling leaflet are both attachments and are emphatically
/// not the same thing to a regulator or to a patient.
/// </summary>
public enum PharmacyAttachmentClassification
{
    /// <summary>A formulary committee's decision, minutes or evidence review.</summary>
    FormularyDecision = 1,

    /// <summary>A compounding worksheet or batch record.</summary>
    CompoundingWorksheet = 2,

    /// <summary>Evidence attached to a controlled-drug record: a count sheet, a discrepancy photograph.</summary>
    ControlledEvidence = 3,

    /// <summary>A controlled-drug destruction certificate (spec §22). Read and written under the controlled-drug permissions.</summary>
    DestructionCertificate = 4,

    /// <summary>A prescription written outside this hospital and entered here (HIS-083).</summary>
    ExternalPrescription = 5,

    /// <summary>A leaflet or instruction sheet given to a patient (HIS-084).</summary>
    CounselingMaterial = 6,

    /// <summary>A certificate of analysis or delivery evidence from pharmaceutical acceptance (HIS-077).</summary>
    AcceptanceEvidence = 7,

    /// <summary>
    /// A destruction certificate for ordinary waste — expired, damaged or excursion-failed stock
    /// (spec §28; HIS-124).
    ///
    /// <para>
    /// Kept apart from <see cref="DestructionCertificate"/> on purpose. That one is a controlled-drug
    /// document and is read under the controlled-drug permissions; making a pharmacist hold
    /// <c>pharmacy:controlled:destroy</c> to file the certificate for four boxes of expired
    /// paracetamol would either block ordinary work or push controlled-drug rights at people who do
    /// not need them. The classification is what decides who may see a document, so two documents
    /// with different audiences are two classifications.
    /// </para>
    /// </summary>
    WasteDestructionCertificate = 10,

    Other = 99,
}

/// <summary>Whether anything looked at the bytes for malware (spec §44).</summary>
public enum AttachmentScanStatus
{
    /// <summary>No scanner was available. Recorded honestly rather than implied clean.</summary>
    NotScanned = 0,

    Clean = 1,

    Infected = 2,
}

/// <summary>
/// A document attached to a pharmacy record (spec §44; HIS-092).
///
/// Metadata here, bytes in the shared file store — the same split EMR's clinical documents and HR's
/// candidate documents already use, so there is one place that knows how to keep a file and one
/// answer to "where did this come from". The entity holds only the opaque storage key the store
/// handed back, never a path.
///
/// Versioned by supersession, never by overwrite. Replacing a compounding worksheet keeps the one
/// that was actually worked from, because the question asked later is "what did the technician have
/// in front of them", and an overwritten file cannot answer it.
/// </summary>
public sealed class PharmacyAttachment : AuditableEntity
{
    public PharmacyAttachmentOwner OwnerType { get; private set; }

    public Guid OwnerId { get; private set; }

    public PharmacyAttachmentClassification Classification { get; private set; }

    /// <summary>1 for the first, then one more each time it is replaced.</summary>
    public int Version { get; private set; }

    /// <summary>Set on the older row when a replacement arrives; null while this is the current one.</summary>
    public Guid? SupersededByAttachmentId { get; private set; }

    public bool IsCurrent => SupersededByAttachmentId is null;

    public string FileName { get; private set; } = null!;

    public string ContentType { get; private set; } = null!;

    public long FileSizeBytes { get; private set; }

    /// <summary>SHA-256 as the store computed it on the way in, so a later read can be checked against it.</summary>
    public string Sha256Hash { get; private set; } = null!;

    /// <summary>Which store holds the bytes, for provenance when the backend changes.</summary>
    public string StorageProvider { get; private set; } = null!;

    public string StorageKey { get; private set; } = null!;

    public AttachmentScanStatus ScanStatus { get; private set; }

    /// <summary>The date the document itself is about, which is rarely the date it was uploaded.</summary>
    public DateOnly? EffectiveDate { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public Guid UploadedByUserId { get; private set; }

    public string? Description { get; private set; }

    private PharmacyAttachment()
    {
    }

    public static PharmacyAttachment Create(
        PharmacyAttachmentOwner ownerType,
        Guid ownerId,
        PharmacyAttachmentClassification classification,
        string fileName,
        string contentType,
        long fileSizeBytes,
        string sha256Hash,
        string storageProvider,
        string storageKey,
        Guid uploadedByUserId,
        DateTimeOffset uploadedAt,
        int version = 1,
        DateOnly? effectiveDate = null,
        string? description = null,
        AttachmentScanStatus scanStatus = AttachmentScanStatus.NotScanned)
    {
        if (ownerId == Guid.Empty)
            throw new ArgumentException("An attachment must belong to a record.", nameof(ownerId));

        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("A file name is required.", nameof(fileName));

        if (string.IsNullOrWhiteSpace(contentType))
            throw new ArgumentException("A content type is required.", nameof(contentType));

        if (fileSizeBytes <= 0)
            throw new ArgumentException("An empty file is not a document.", nameof(fileSizeBytes));

        if (string.IsNullOrWhiteSpace(sha256Hash))
            throw new ArgumentException("A content hash is required -- it is what makes a later read checkable.", nameof(sha256Hash));

        if (string.IsNullOrWhiteSpace(storageKey))
            throw new ArgumentException("A storage key is required.", nameof(storageKey));

        if (uploadedByUserId == Guid.Empty)
            throw new ArgumentException("An uploading user is required.", nameof(uploadedByUserId));

        if (version < 1)
            throw new ArgumentOutOfRangeException(nameof(version), "Versions start at one.");

        return new PharmacyAttachment
        {
            OwnerType = ownerType,
            OwnerId = ownerId,
            Classification = classification,
            Version = version,
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            FileSizeBytes = fileSizeBytes,
            Sha256Hash = sha256Hash.Trim().ToLowerInvariant(),
            StorageProvider = storageProvider.Trim(),
            StorageKey = storageKey.Trim(),
            UploadedByUserId = uploadedByUserId,
            UploadedAt = uploadedAt,
            EffectiveDate = effectiveDate,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            ScanStatus = scanStatus,
        };
    }

    /// <summary>
    /// Points this version at the one that replaced it. The bytes are left where they are: the
    /// superseded worksheet is what the technician actually worked from, and deleting it would make
    /// the version chain a record of what is current rather than a record of what happened.
    /// </summary>
    public void SupersededBy(Guid attachmentId)
    {
        if (attachmentId == Id)
            throw new ArgumentException("An attachment cannot supersede itself.", nameof(attachmentId));

        if (SupersededByAttachmentId is not null)
            throw new InvalidOperationException("This version has already been superseded.");

        SupersededByAttachmentId = attachmentId;
    }

    public void RecordScan(AttachmentScanStatus status) => ScanStatus = status;

    /// <summary>Whether bytes read back now are the bytes that were stored.</summary>
    public bool Matches(string sha256Hash) =>
        !string.IsNullOrWhiteSpace(sha256Hash)
        && string.Equals(Sha256Hash, sha256Hash.Trim(), StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// One download of one attachment (spec §44 "download audit"; HIS-092).
///
/// The same argument as the controlled-drug access log: a download is a read, so the ordinary
/// mutation audit never sees it, and "who took a copy of this destruction certificate" is exactly
/// the question somebody asks afterwards.
/// </summary>
public sealed class PharmacyAttachmentDownload : AuditableEntity
{
    public Guid PharmacyAttachmentId { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset DownloadedAt { get; private set; }

    /// <summary>False when the bytes did not hash to what was stored — worth keeping, not only logging.</summary>
    public bool HashVerified { get; private set; }

    private PharmacyAttachmentDownload()
    {
    }

    public static PharmacyAttachmentDownload Record(
        Guid pharmacyAttachmentId, Guid userId, DateTimeOffset downloadedAt, bool hashVerified)
    {
        if (pharmacyAttachmentId == Guid.Empty)
            throw new ArgumentException("An attachment is required.", nameof(pharmacyAttachmentId));

        if (userId == Guid.Empty)
            throw new ArgumentException("A downloading user is required.", nameof(userId));

        return new PharmacyAttachmentDownload
        {
            PharmacyAttachmentId = pharmacyAttachmentId,
            UserId = userId,
            DownloadedAt = downloadedAt,
            HashVerified = hashVerified,
        };
    }
}

/// <summary>
/// What a classification takes to see and to attach (spec §44; HIS-092).
///
/// Held here rather than on the command, because the command's own permission is "may this person
/// use attachments at all" and this is the different question of whether they may see *this kind*.
/// A destruction certificate is a controlled-drug record whatever table it is filed under.
/// </summary>
public static class PharmacyAttachmentAccess
{
    /// <summary>The extra permission a classification demands to read, beyond the attachment read itself.</summary>
    public static string? ReadPermission(PharmacyAttachmentClassification classification) => classification switch
    {
        PharmacyAttachmentClassification.ControlledEvidence => "pharmacy:controlled:read",
        PharmacyAttachmentClassification.DestructionCertificate => "pharmacy:controlled:read",
        PharmacyAttachmentClassification.FormularyDecision => "pharmacy:formulary:read",
        PharmacyAttachmentClassification.CompoundingWorksheet => "pharmacy:compounding:read",
        PharmacyAttachmentClassification.ExternalPrescription => "pharmacy:outpatient:read",
        PharmacyAttachmentClassification.CounselingMaterial => "pharmacy:counseling:read",
        PharmacyAttachmentClassification.AcceptanceEvidence => "pharmacy:acceptance:read",
        PharmacyAttachmentClassification.WasteDestructionCertificate => "pharmacy:destruction:read",
        _ => null,
    };

    /// <summary>The extra permission a classification demands to attach or replace.</summary>
    public static string? WritePermission(PharmacyAttachmentClassification classification) => classification switch
    {
        PharmacyAttachmentClassification.ControlledEvidence => "pharmacy:controlled:reconcile",
        PharmacyAttachmentClassification.DestructionCertificate => "pharmacy:controlled:destroy",
        PharmacyAttachmentClassification.FormularyDecision => "pharmacy:formulary:govern",
        PharmacyAttachmentClassification.CompoundingWorksheet => "pharmacy:compounding:prepare",
        PharmacyAttachmentClassification.ExternalPrescription => "pharmacy:outpatient:enter-external",
        PharmacyAttachmentClassification.CounselingMaterial => "pharmacy:counseling:record",
        PharmacyAttachmentClassification.AcceptanceEvidence => "pharmacy:acceptance:record",
        PharmacyAttachmentClassification.WasteDestructionCertificate => "pharmacy:destruction:write",
        _ => null,
    };

    /// <summary>
    /// What may be uploaded. A deliberately short list: a pharmacy attachment is a document or a
    /// photograph of one, and everything else on this list would be somebody using the attachment
    /// store as a file share.
    /// </summary>
    public static readonly string[] AllowedContentTypes =
    [
        "application/pdf",
        "image/jpeg",
        "image/png",
        "image/tiff",
        "text/plain",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
    ];

    /// <summary>25 MB. Large enough for a scanned multi-page certificate, small enough that nobody files a video here.</summary>
    public const long MaxFileSizeBytes = 25L * 1024 * 1024;

    public static bool IsAllowedContentType(string? contentType) =>
        contentType is not null
        && AllowedContentTypes.Contains(contentType.Trim(), StringComparer.OrdinalIgnoreCase);

    /// <summary>The store's category for pharmacy attachments, so modules never collide on disk.</summary>
    public const string StorageCategory = "pharmacy/attachments";
}
