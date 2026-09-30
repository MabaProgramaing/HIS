using System.Security.Cryptography;
using System.Text;
using GreenLand.Application.Features.Pharmacy.Attachments;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Documents attached to pharmacy records (spec §44; HIS-092): versioned by supersession, gated by
/// what kind of document they are, and hashed on the way out so a file that changed under the record
/// is noticed when somebody relies on it.
/// </summary>
public class PharmacyAttachmentTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeFileStorageService _storage = new();

    private readonly FakeCurrentUserService _currentUser = new()
    {
        UserId = Guid.NewGuid(),
        GrantedPermissions = ["pharmacy:attachments:read", "pharmacy:attachments:write", "pharmacy:compounding:prepare", "pharmacy:compounding:read"],
    };

    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    private UploadPharmacyAttachmentCommandHandler Upload() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _storage, _currentUser, _clock);

    private DownloadPharmacyAttachmentCommandHandler Download() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _storage, _currentUser, _clock);

    private PharmacyAttachmentsQueryHandler List() => new(_fixture.DbContext, _currentUser);

    private static byte[] Bytes(string content) => Encoding.UTF8.GetBytes(content);

    private static UploadPharmacyAttachmentCommand Worksheet(Guid ownerId, string content, Guid? replaces = null) =>
        new(
            PharmacyAttachmentOwner.CompoundingOrder,
            ownerId,
            PharmacyAttachmentClassification.CompoundingWorksheet,
            "worksheet.pdf",
            "application/pdf",
            Bytes(content),
            replaces);

    [Fact]
    public async Task AnAttachmentKeepsItsHashAndItsStoreProvenance()
    {
        await SeedUserAsync();
        var ownerId = Guid.NewGuid();

        var result = await Upload().Handle(Worksheet(ownerId, "batch record v1"), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var dto = result.Value;
        Assert.Equal(1, dto.Version);
        Assert.True(dto.IsCurrent);
        Assert.Equal("Fake", dto.StorageProvider);
        Assert.Equal(Bytes("batch record v1").LongLength, dto.FileSizeBytes);

        // The hash is the store's, computed over the bytes that were actually written.
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Bytes("batch record v1"))), dto.Sha256Hash);

        // Nothing scanned it, and the record says so rather than implying it is clean.
        Assert.Equal(AttachmentScanStatus.NotScanned, dto.ScanStatus);
    }

    [Fact]
    public async Task ReplacingAVersion_KeepsTheOneSomebodyActuallyWorkedFrom()
    {
        await SeedUserAsync();
        var ownerId = Guid.NewGuid();

        var first = await Upload().Handle(Worksheet(ownerId, "batch record v1"), CancellationToken.None);
        Assert.True(first.IsSuccess);

        var second = await Upload().Handle(Worksheet(ownerId, "batch record v2", first.Value.Id), CancellationToken.None);
        Assert.True(second.IsSuccess, second.IsFailure ? second.FirstError.Message : null);
        Assert.Equal(2, second.Value.Version);

        _fixture.DbContext.ChangeTracker.Clear();

        // The old row points at its replacement and is no longer current -- and its bytes are still
        // there, which is the whole point: it is what the technician had in front of them.
        var superseded = await _fixture.DbContext.PharmacyAttachments.SingleAsync(a => a.Id == first.Value.Id);
        Assert.Equal(second.Value.Id, superseded.SupersededByAttachmentId);
        Assert.False(superseded.IsCurrent);

        var fetchedOld = await Download().Handle(new DownloadPharmacyAttachmentCommand(first.Value.Id), CancellationToken.None);
        Assert.True(fetchedOld.IsSuccess);
        Assert.Equal("batch record v1", Encoding.UTF8.GetString(fetchedOld.Value.Content));

        // The panel shows the current one; the history is asked for.
        var current = await List().Handle(
            new PharmacyAttachmentsQuery(PharmacyAttachmentOwner.CompoundingOrder, ownerId), CancellationToken.None);
        Assert.Equal(second.Value.Id, Assert.Single(current.Value).Id);

        var all = await List().Handle(
            new PharmacyAttachmentsQuery(PharmacyAttachmentOwner.CompoundingOrder, ownerId, IncludeSuperseded: true),
            CancellationToken.None);
        Assert.Equal(2, all.Value.Count);
    }

    [Fact]
    public async Task AVersionThatHasAlreadyBeenReplaced_CannotBeReplacedAgain()
    {
        await SeedUserAsync();
        var ownerId = Guid.NewGuid();

        var first = await Upload().Handle(Worksheet(ownerId, "v1"), CancellationToken.None);
        await Upload().Handle(Worksheet(ownerId, "v2", first.Value.Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var third = await Upload().Handle(Worksheet(ownerId, "v3", first.Value.Id), CancellationToken.None);

        Assert.True(third.IsFailure);
        Assert.Equal("PharmacyAttachment.AlreadySuperseded", third.FirstError.Code);
    }

    [Fact]
    public async Task AReplacementBelongsToTheSameRecord()
    {
        await SeedUserAsync();

        var first = await Upload().Handle(Worksheet(Guid.NewGuid(), "v1"), CancellationToken.None);
        var elsewhere = await Upload().Handle(Worksheet(Guid.NewGuid(), "v2", first.Value.Id), CancellationToken.None);

        Assert.True(elsewhere.IsFailure);
        Assert.Equal("PharmacyAttachment.DifferentOwner", elsewhere.FirstError.Code);
    }

    [Fact]
    public async Task TheClassificationDecidesWhoMaySeeIt_NotOnlyTheAttachmentPermission()
    {
        await SeedUserAsync();
        var ownerId = Guid.NewGuid();

        // A destruction certificate takes the controlled-drug destroy permission to attach.
        var refused = await Upload().Handle(
            new UploadPharmacyAttachmentCommand(
                PharmacyAttachmentOwner.ControlledDestruction, ownerId,
                PharmacyAttachmentClassification.DestructionCertificate,
                "certificate.pdf", "application/pdf", Bytes("destroyed 5 amps")),
            CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("PharmacyAttachment.ClassificationForbidden", refused.FirstError.Code);
        Assert.Contains("pharmacy:controlled:destroy", refused.FirstError.Message);

        _currentUser.GrantedPermissions =
            [.. _currentUser.GrantedPermissions, "pharmacy:controlled:destroy", "pharmacy:controlled:read"];

        var allowed = await Upload().Handle(
            new UploadPharmacyAttachmentCommand(
                PharmacyAttachmentOwner.ControlledDestruction, ownerId,
                PharmacyAttachmentClassification.DestructionCertificate,
                "certificate.pdf", "application/pdf", Bytes("destroyed 5 amps")),
            CancellationToken.None);

        Assert.True(allowed.IsSuccess, allowed.IsFailure ? allowed.FirstError.Message : null);

        // Take the read permission away and the certificate is not listed -- and the six documents a
        // person IS entitled to are still listed, rather than the whole panel erroring.
        _currentUser.GrantedPermissions = ["pharmacy:attachments:read", "pharmacy:attachments:write"];

        var listed = await List().Handle(
            new PharmacyAttachmentsQuery(PharmacyAttachmentOwner.ControlledDestruction, ownerId), CancellationToken.None);

        Assert.True(listed.IsSuccess);
        Assert.Empty(listed.Value);

        var download = await Download().Handle(new DownloadPharmacyAttachmentCommand(allowed.Value.Id), CancellationToken.None);
        Assert.True(download.IsFailure);
        Assert.Equal("PharmacyAttachment.ClassificationForbidden", download.FirstError.Code);
    }

    [Fact]
    public async Task EveryDownloadIsRecorded_WithWhetherTheBytesStillHashToWhatWasStored()
    {
        await SeedUserAsync();
        var ownerId = Guid.NewGuid();

        var uploaded = await Upload().Handle(Worksheet(ownerId, "batch record"), CancellationToken.None);

        var download = await Download().Handle(
            new DownloadPharmacyAttachmentCommand(uploaded.Value.Id), CancellationToken.None);

        Assert.True(download.IsSuccess, download.IsFailure ? download.FirstError.Message : null);
        Assert.True(download.Value.HashVerified);
        Assert.Equal("batch record", Encoding.UTF8.GetString(download.Value.Content));

        _fixture.DbContext.ChangeTracker.Clear();

        var audit = await _fixture.DbContext.PharmacyAttachmentDownloads.SingleAsync();
        Assert.Equal(uploaded.Value.Id, audit.PharmacyAttachmentId);
        Assert.Equal(_currentUser.UserId, audit.UserId);
        Assert.True(audit.HashVerified);

        var log = await new PharmacyAttachmentDownloadsQueryHandler(_fixture.DbContext)
            .Handle(new PharmacyAttachmentDownloadsQuery(uploaded.Value.Id), CancellationToken.None);

        Assert.True(log.IsSuccess);
        Assert.Single(log.Value);
    }

    [Fact]
    public async Task AFileThatChangedUnderTheRecord_IsNoticedWhenSomebodyReliesOnIt()
    {
        await SeedUserAsync();
        var ownerId = Guid.NewGuid();

        var uploaded = await Upload().Handle(Worksheet(ownerId, "batch record"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // Somebody rewrote the bytes behind the store's back. The record still says what it always
        // said, and the mismatch surfaces at the moment the file is relied on.
        var stored = await _fixture.DbContext.PharmacyAttachments.AsNoTracking().SingleAsync(a => a.Id == uploaded.Value.Id);
        await _storage.OverwriteAsync(stored.StorageKey, Bytes("tampered"));

        var download = await Download().Handle(
            new DownloadPharmacyAttachmentCommand(uploaded.Value.Id), CancellationToken.None);

        Assert.True(download.IsSuccess);
        Assert.False(download.Value.HashVerified);

        _fixture.DbContext.ChangeTracker.Clear();
        var audit = await _fixture.DbContext.PharmacyAttachmentDownloads.SingleAsync();
        Assert.False(audit.HashVerified);
    }

    [Fact]
    public void WhatMayBeAttached_IsAShortList()
    {
        Assert.True(PharmacyAttachmentAccess.IsAllowedContentType("application/pdf"));
        Assert.True(PharmacyAttachmentAccess.IsAllowedContentType("IMAGE/PNG"));

        // An executable, a video, or nothing at all: the attachment store is not a file share.
        Assert.False(PharmacyAttachmentAccess.IsAllowedContentType("application/x-msdownload"));
        Assert.False(PharmacyAttachmentAccess.IsAllowedContentType("video/mp4"));
        Assert.False(PharmacyAttachmentAccess.IsAllowedContentType(null));

        var validator = new UploadPharmacyAttachmentCommandValidator();

        var tooBig = new UploadPharmacyAttachmentCommand(
            PharmacyAttachmentOwner.FormularyEntry, Guid.NewGuid(), PharmacyAttachmentClassification.FormularyDecision,
            "minutes.pdf", "application/pdf", new byte[PharmacyAttachmentAccess.MaxFileSizeBytes + 1]);

        Assert.False(validator.Validate(tooBig).IsValid);

        var wrongType = new UploadPharmacyAttachmentCommand(
            PharmacyAttachmentOwner.FormularyEntry, Guid.NewGuid(), PharmacyAttachmentClassification.FormularyDecision,
            "minutes.exe", "application/x-msdownload", Bytes("x"));

        Assert.False(validator.Validate(wrongType).IsValid);
    }

    [Fact]
    public void AnAttachmentCannotSupersedeItself_NorBeSupersededTwice()
    {
        var attachment = PharmacyAttachment.Create(
            PharmacyAttachmentOwner.FormularyEntry, Guid.NewGuid(), PharmacyAttachmentClassification.FormularyDecision,
            "minutes.pdf", "application/pdf", 12, "abc", "Fake", "key", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => attachment.SupersededBy(attachment.Id));

        attachment.SupersededBy(Guid.NewGuid());
        Assert.Throws<InvalidOperationException>(() => attachment.SupersededBy(Guid.NewGuid()));
    }

    [Fact]
    public async Task AnInfectedAttachmentIsNotHandedOver()
    {
        await SeedUserAsync();
        var ownerId = Guid.NewGuid();

        var uploaded = await Upload().Handle(Worksheet(ownerId, "batch record"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var stored = await _fixture.DbContext.PharmacyAttachments.SingleAsync(a => a.Id == uploaded.Value.Id);
        stored.RecordScan(AttachmentScanStatus.Infected);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var download = await Download().Handle(
            new DownloadPharmacyAttachmentCommand(uploaded.Value.Id), CancellationToken.None);

        Assert.True(download.IsFailure);
        Assert.Equal("PharmacyAttachment.Infected", download.FirstError.Code);
    }

    private async Task SeedUserAsync()
    {
        var user = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));

        _fixture.DbContext.AppUsers.Add(user);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _currentUser.UserId = user.Id;
    }

    public void Dispose() => _fixture.Dispose();
}
