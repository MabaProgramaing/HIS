using System.Security.Cryptography;
using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Attachments;

// ---- Documents and attachments (spec §44; HIS-092) ----------------------------------------------
//
// Metadata in pharmacy tables, bytes in the shared store — the split EMR's clinical documents and
// HR's candidate documents already use. The store is `IFileStorageService` (the task block guessed
// `IDocumentStore`; the name in this codebase is IFileStorageService and it is the same idea).
//
// Two decisions carry the feature. Versioning is by supersession rather than overwrite, because the
// question asked later is "what did the technician actually have in front of them" and an
// overwritten file cannot answer it. And the classification decides who may look: a destruction
// certificate is a controlled-drug record whatever table it is filed under, so reading one takes the
// controlled-drug permission on top of the attachment permission.

public sealed record PharmacyAttachmentDto(
    Guid Id,
    PharmacyAttachmentOwner OwnerType,
    Guid OwnerId,
    PharmacyAttachmentClassification Classification,
    int Version,
    Guid? SupersededByAttachmentId,
    bool IsCurrent,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string Sha256Hash,
    string StorageProvider,
    AttachmentScanStatus ScanStatus,
    DateOnly? EffectiveDate,
    DateTimeOffset UploadedAt,
    Guid UploadedByUserId,
    string UploadedByName,
    string? Description);

/// <param name="HashVerified">Whether the bytes read back hashed to what was stored.</param>
public sealed record PharmacyAttachmentContentDto(
    Guid Id,
    string FileName,
    string ContentType,
    byte[] Content,
    bool HashVerified);

// ---- List ----------------------------------------------------------------------------------------

/// <param name="IncludeSuperseded">Off by default: the panel shows what is current, and the history is asked for.</param>
public sealed record PharmacyAttachmentsQuery(
    PharmacyAttachmentOwner OwnerType,
    Guid OwnerId,
    bool IncludeSuperseded = false)
    : IQuery<Result<IReadOnlyList<PharmacyAttachmentDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:attachments:read";
}

public sealed class PharmacyAttachmentsQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<PharmacyAttachmentsQuery, Result<IReadOnlyList<PharmacyAttachmentDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyAttachmentDto>>> Handle(
        PharmacyAttachmentsQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.PharmacyAttachments.AsNoTracking()
            .Where(a => a.OwnerType == request.OwnerType && a.OwnerId == request.OwnerId)
            .Where(a => request.IncludeSuperseded || a.SupersededByAttachmentId == null)
            .Select(a => new PharmacyAttachmentDto(
                a.Id,
                a.OwnerType,
                a.OwnerId,
                a.Classification,
                a.Version,
                a.SupersededByAttachmentId,
                a.SupersededByAttachmentId == null,
                a.FileName,
                a.ContentType,
                a.FileSizeBytes,
                a.Sha256Hash,
                a.StorageProvider,
                a.ScanStatus,
                a.EffectiveDate,
                a.UploadedAt,
                a.UploadedByUserId,
                dbContext.AppUsers.Where(u => u.Id == a.UploadedByUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault() ?? string.Empty,
                a.Description))
            .ToListAsync(cancellationToken);

        // A classification the caller may not see is not listed. Filtered here rather than refused,
        // because a panel that errors on a record carrying one restricted document would hide the
        // six they are entitled to.
        var visible = rows
            .Where(a => PharmacyAttachmentAccess.ReadPermission(a.Classification) is not { } permission
                        || currentUser.HasPermission(permission))
            .OrderByDescending(a => a.Version)
            .ThenBy(a => a.FileName)
            .ToList();

        return Result.Success<IReadOnlyList<PharmacyAttachmentDto>>(visible);
    }
}

// ---- Upload ----------------------------------------------------------------------------------------

/// <param name="ReplacesAttachmentId">The version this supersedes. The old row and its bytes stay.</param>
public sealed record UploadPharmacyAttachmentCommand(
    PharmacyAttachmentOwner OwnerType,
    Guid OwnerId,
    PharmacyAttachmentClassification Classification,
    string FileName,
    string ContentType,
    byte[] Content,
    Guid? ReplacesAttachmentId = null,
    DateOnly? EffectiveDate = null,
    string? Description = null) : ICommand<Result<PharmacyAttachmentDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:attachments:write";

    public string EntityName => "PharmacyAttachment";

    public string? EntityId => OwnerId.ToString();

    public string? Summary =>
        $"{Classification} attached to {OwnerType} {OwnerId}: {FileName}"
        + (ReplacesAttachmentId is null ? string.Empty : $" (replaces {ReplacesAttachmentId})");
}

public sealed class UploadPharmacyAttachmentCommandValidator : AbstractValidator<UploadPharmacyAttachmentCommand>
{
    public UploadPharmacyAttachmentCommandValidator()
    {
        RuleFor(x => x.OwnerId).NotEmpty();
        RuleFor(x => x.OwnerType).IsInEnum();
        RuleFor(x => x.Classification).IsInEnum();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(260);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Content).NotEmpty().WithMessage("An empty file is not a document.");

        RuleFor(x => x.ContentType)
            .Must(PharmacyAttachmentAccess.IsAllowedContentType)
            .WithMessage("That file type cannot be attached to a pharmacy record.");

        RuleFor(x => x.Content)
            .Must(content => content is null || content.LongLength <= PharmacyAttachmentAccess.MaxFileSizeBytes)
            .WithMessage($"An attachment may be at most {PharmacyAttachmentAccess.MaxFileSizeBytes / (1024 * 1024)} MB.");
    }
}

public sealed class UploadPharmacyAttachmentCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IFileStorageService fileStorage,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<UploadPharmacyAttachmentCommand, Result<PharmacyAttachmentDto>>
{
    public async Task<Result<PharmacyAttachmentDto>> Handle(
        UploadPharmacyAttachmentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<PharmacyAttachmentDto>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));
        }

        // The classification's own permission, on top of the command's. A destruction certificate is
        // a controlled-drug record whatever table it is filed under.
        if (PharmacyAttachmentAccess.WritePermission(request.Classification) is { } required
            && !currentUser.HasPermission(required))
        {
            return Result.Failure<PharmacyAttachmentDto>(Error.Forbidden(
                "PharmacyAttachment.ClassificationForbidden",
                $"Attaching a {request.Classification} document needs the '{required}' permission."));
        }

        PharmacyAttachment? replaced = null;
        var version = 1;

        if (request.ReplacesAttachmentId is { } replacesId)
        {
            replaced = await dbContext.PharmacyAttachments.FirstOrDefaultAsync(a => a.Id == replacesId, cancellationToken);

            if (replaced is null)
            {
                return Result.Failure<PharmacyAttachmentDto>(
                    Error.NotFound("PharmacyAttachment.NotFound", "The attachment being replaced does not exist."));
            }

            if (replaced.OwnerType != request.OwnerType || replaced.OwnerId != request.OwnerId)
            {
                return Result.Failure<PharmacyAttachmentDto>(Error.Validation(
                    "PharmacyAttachment.DifferentOwner",
                    "A replacement belongs to the same record as the version it replaces."));
            }

            if (!replaced.IsCurrent)
            {
                return Result.Failure<PharmacyAttachmentDto>(Error.Conflict(
                    "PharmacyAttachment.AlreadySuperseded",
                    "That version has already been replaced; replace the current one."));
            }

            version = replaced.Version + 1;
        }

        using var content = new MemoryStream(request.Content, writable: false);

        var stored = await fileStorage.SaveAsync(
            content, request.FileName, PharmacyAttachmentAccess.StorageCategory, cancellationToken);

        PharmacyAttachment attachment;

        try
        {
            attachment = PharmacyAttachment.Create(
                request.OwnerType,
                request.OwnerId,
                request.Classification,
                request.FileName,
                request.ContentType,
                stored.FileSizeBytes,
                stored.Sha256Hash,
                fileStorage.ProviderName,
                stored.StoragePath,
                userId,
                clock.UtcNow,
                version,
                request.EffectiveDate,
                request.Description);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<PharmacyAttachmentDto>(Error.Validation("PharmacyAttachment.Invalid", ex.Message));
        }

        await unitOfWork.Repository<PharmacyAttachment>().AddAsync(attachment, cancellationToken);

        // The old version keeps its bytes: it is what somebody actually worked from.
        replaced?.SupersededBy(attachment.Id);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var uploaderName = await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Name.FirstName + " " + u.Name.LastName)
            .FirstOrDefaultAsync(cancellationToken);

        return Result.Success(Map(attachment, uploaderName ?? string.Empty));
    }

    internal static PharmacyAttachmentDto Map(PharmacyAttachment a, string uploadedByName) => new(
        a.Id, a.OwnerType, a.OwnerId, a.Classification, a.Version, a.SupersededByAttachmentId, a.IsCurrent,
        a.FileName, a.ContentType, a.FileSizeBytes, a.Sha256Hash, a.StorageProvider, a.ScanStatus,
        a.EffectiveDate, a.UploadedAt, a.UploadedByUserId, uploadedByName, a.Description);
}

// ---- Download --------------------------------------------------------------------------------------

/// <summary>
/// Reads an attachment back and records that somebody did (spec §44). A command rather than a query
/// because the audit row is written with the read: a download that reached somebody's laptop and one
/// that was never recorded must not be the same thing.
/// </summary>
public sealed record DownloadPharmacyAttachmentCommand(Guid Id)
    : ICommand<Result<PharmacyAttachmentContentDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:attachments:read";

    public string EntityName => "PharmacyAttachment";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Pharmacy attachment {Id} downloaded";
}

public sealed class DownloadPharmacyAttachmentCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IFileStorageService fileStorage,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<DownloadPharmacyAttachmentCommand, Result<PharmacyAttachmentContentDto>>
{
    public async Task<Result<PharmacyAttachmentContentDto>> Handle(
        DownloadPharmacyAttachmentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<PharmacyAttachmentContentDto>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));
        }

        var attachment = await dbContext.PharmacyAttachments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (attachment is null)
        {
            return Result.Failure<PharmacyAttachmentContentDto>(
                Error.NotFound("PharmacyAttachment.NotFound", "The attachment does not exist."));
        }

        if (PharmacyAttachmentAccess.ReadPermission(attachment.Classification) is { } required
            && !currentUser.HasPermission(required))
        {
            return Result.Failure<PharmacyAttachmentContentDto>(Error.Forbidden(
                "PharmacyAttachment.ClassificationForbidden",
                $"Reading a {attachment.Classification} document needs the '{required}' permission."));
        }

        // An infected file is not handed over, whatever the permissions say.
        if (attachment.ScanStatus is AttachmentScanStatus.Infected)
        {
            return Result.Failure<PharmacyAttachmentContentDto>(Error.Conflict(
                "PharmacyAttachment.Infected", "This attachment was found to be infected and cannot be downloaded."));
        }

        byte[] bytes;

        try
        {
            await using var stream = await fileStorage.OpenReadAsync(attachment.StorageKey, cancellationToken);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);
            bytes = buffer.ToArray();
        }
        catch (FileNotFoundException)
        {
            return Result.Failure<PharmacyAttachmentContentDto>(Error.NotFound(
                "PharmacyAttachment.ContentMissing",
                "The stored file for this attachment could not be found. The record is kept; the bytes are not there."));
        }

        // Hashed on the way out and compared with what was stored. A file that has changed under the
        // record is worth knowing about at the moment somebody relies on it, not at the next audit.
        var verified = attachment.Matches(Convert.ToHexStringLower(SHA256.HashData(bytes)));

        dbContext.PharmacyAttachmentDownloads.Add(
            PharmacyAttachmentDownload.Record(attachment.Id, userId, clock.UtcNow, verified));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new PharmacyAttachmentContentDto(
            attachment.Id, attachment.FileName, attachment.ContentType, bytes, verified));
    }
}

// ---- Download audit ---------------------------------------------------------------------------------

public sealed record PharmacyAttachmentDownloadDto(
    Guid Id,
    Guid PharmacyAttachmentId,
    string FileName,
    Guid UserId,
    string UserName,
    DateTimeOffset DownloadedAt,
    bool HashVerified);

public sealed record PharmacyAttachmentDownloadsQuery(Guid? PharmacyAttachmentId = null, int Take = 200)
    : IQuery<Result<IReadOnlyList<PharmacyAttachmentDownloadDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:attachments:read";
}

public sealed class PharmacyAttachmentDownloadsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<PharmacyAttachmentDownloadsQuery, Result<IReadOnlyList<PharmacyAttachmentDownloadDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyAttachmentDownloadDto>>> Handle(
        PharmacyAttachmentDownloadsQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.PharmacyAttachmentDownloads.AsNoTracking()
            .Where(d => request.PharmacyAttachmentId == null || d.PharmacyAttachmentId == request.PharmacyAttachmentId)
            .Select(d => new PharmacyAttachmentDownloadDto(
                d.Id,
                d.PharmacyAttachmentId,
                dbContext.PharmacyAttachments.Where(a => a.Id == d.PharmacyAttachmentId).Select(a => a.FileName).FirstOrDefault() ?? string.Empty,
                d.UserId,
                dbContext.AppUsers.Where(u => u.Id == d.UserId).Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault() ?? string.Empty,
                d.DownloadedAt,
                d.HashVerified))
            .ToListAsync(cancellationToken);

        // Materialised before ordering: SQLite cannot ORDER BY a DateTimeOffset.
        return Result.Success<IReadOnlyList<PharmacyAttachmentDownloadDto>>(
            rows.OrderByDescending(d => d.DownloadedAt).Take(Math.Clamp(request.Take, 1, 1000)).ToList());
    }
}
