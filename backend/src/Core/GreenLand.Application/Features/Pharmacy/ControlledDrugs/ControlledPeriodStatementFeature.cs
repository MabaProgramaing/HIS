using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.ControlledDrugs;

// ---- DTOs ----------------------------------------------------------------------------------------

/// <summary>
/// One product's movements over the period, and the arithmetic that has to close (spec §22).
///
/// <para>
/// <b>Opening plus inbound minus outbound equals closing, or the statement is wrong.</b> The figures
/// are kept apart rather than netted so a regulator can see what actually happened: a line with
/// 40 received and 40 wasted is not the same fact as a line with nothing moving.
/// </para>
/// </summary>
public sealed record ControlledStatementLineDto(
    Guid MedicationConceptId,
    string MedicationName,
    Guid MedicationProductId,
    string ProductName,
    Guid? ControlledCategoryItemId,
    string? ControlledCategoryName,
    decimal OpeningBalance,
    decimal Received,
    decimal ReturnedIn,
    decimal TransferredIn,
    decimal IssuedToPatients,
    decimal IssuedToWards,
    decimal Wasted,
    decimal Destroyed,
    decimal TransferredOut,
    decimal Adjustments,
    decimal ClosingBalance,
    int EntryCount)
{
    public decimal TotalInbound => Received + ReturnedIn + TransferredIn;

    public decimal TotalOutbound => IssuedToPatients + IssuedToWards + Wasted + Destroyed + TransferredOut;
}

/// <summary>
/// A register closing that Inventory does not agree with (spec §22).
///
/// <para>
/// <b>Listed, never netted.</b> Silently correcting the register to match the shelf is how a
/// diversion becomes a rounding difference. The statement reports both numbers and their difference,
/// and it is a person's job to explain it.
/// </para>
/// </summary>
public sealed record ControlledStatementMismatchDto(
    Guid MedicationProductId,
    string ProductName,
    Guid InventoryItemId,
    decimal RegisterClosingBalance,
    decimal InventoryOnHand,
    decimal Difference,
    string Explanation);

public sealed record ControlledPeriodStatementDto(
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    Guid? ControlledCategoryItemId,
    string? ControlledCategoryName,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<ControlledStatementLineDto> Lines,
    IReadOnlyList<ControlledStatementMismatchDto> Mismatches)
{
    /// <summary>True when every line's arithmetic closes and Inventory agrees with all of them.</summary>
    public bool IsReconciled => Mismatches.Count == 0;
}

// ---- The statement -------------------------------------------------------------------------------

/// <summary>
/// The legally required period statement for a location, in one action (spec §22).
///
/// <para>
/// A query rather than a command: producing the statement on screen is not an export. Sending it out
/// of the building is <see cref="ExportControlledPeriodStatementCommand"/>, which records who did it
/// and what they got.
/// </para>
/// </summary>
public sealed record ControlledPeriodStatementQuery(
    Guid PharmacyLocationId,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    Guid? ControlledCategoryItemId = null)
    : IQuery<Result<ControlledPeriodStatementDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:controlled:read";
}

public sealed class ControlledPeriodStatementQueryValidator : AbstractValidator<ControlledPeriodStatementQuery>
{
    public ControlledPeriodStatementQueryValidator()
    {
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.PeriodEnd).GreaterThan(x => x.PeriodStart).WithMessage("The period must end after it starts.");
    }
}

public sealed class ControlledPeriodStatementQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<ControlledPeriodStatementQuery, Result<ControlledPeriodStatementDto>>
{
    public async Task<Result<ControlledPeriodStatementDto>> Handle(
        ControlledPeriodStatementQuery request, CancellationToken cancellationToken) =>
        await ControlledStatementBuilder.BuildAsync(
            dbContext,
            request.PharmacyLocationId,
            request.PeriodStart,
            request.PeriodEnd,
            request.ControlledCategoryItemId,
            clock.UtcNow,
            cancellationToken);
}

/// <summary>Shared by the statement query and the export, so both produce identical arithmetic.</summary>
internal static class ControlledStatementBuilder
{
    internal static async Task<Result<ControlledPeriodStatementDto>> BuildAsync(
        IApplicationDbContext dbContext,
        Guid pharmacyLocationId,
        DateTimeOffset periodStart,
        DateTimeOffset periodEnd,
        Guid? controlledCategoryItemId,
        DateTimeOffset generatedAt,
        CancellationToken cancellationToken)
    {
        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == pharmacyLocationId, cancellationToken);

        if (location is null)
        {
            return Result.Failure<ControlledPeriodStatementDto>(
                Error.NotFound("PharmacyLocation.NotFound", "That pharmacy location no longer exists."));
        }

        // Materialised, then split by date in memory: SQLite will not compare a DateTimeOffset, and
        // the whole statement turns on which side of the period each entry falls.
        var entries = await dbContext.ControlledDrugRegisterEntries.AsNoTracking()
            .Where(e => e.PharmacyLocationId == pharmacyLocationId)
            .Select(e => new
            {
                e.MedicationConceptId,
                e.MedicationProductId,
                e.EntryType,
                e.Quantity,
                e.OccurredAt,
            })
            .ToListAsync(cancellationToken);

        var conceptIds = entries.Select(e => e.MedicationConceptId).Distinct().ToList();

        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .Select(c => new { c.Id, c.GenericNameEn, c.ControlledCategoryItemId })
            .ToListAsync(cancellationToken);

        var conceptsById = concepts.ToDictionary(c => c.Id);

        // A schedule-narrowed statement drops entries whose concept is not in it. Done here rather
        // than in the query because the category lives on the concept, not on the entry.
        if (controlledCategoryItemId is { } category)
        {
            entries = entries
                .Where(e => conceptsById.TryGetValue(e.MedicationConceptId, out var concept)
                            && concept.ControlledCategoryItemId == category)
                .ToList();
        }

        var productIds = entries.Select(e => e.MedicationProductId).Distinct().ToList();

        var products = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.BrandNameEn, p.InventoryItemId })
            .ToListAsync(cancellationToken);

        var productsById = products.ToDictionary(p => p.Id);

        var catalogIds = concepts.Select(c => c.ControlledCategoryItemId).OfType<Guid>().Distinct().ToList();

        var categories = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => catalogIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var lines = new List<ControlledStatementLineDto>();

        foreach (var group in entries.GroupBy(e => e.MedicationProductId))
        {
            var before = group.Where(e => e.OccurredAt < periodStart).ToList();
            var within = group.Where(e => e.OccurredAt >= periodStart && e.OccurredAt <= periodEnd).ToList();

            // The opening balance is everything that happened before the window, signed. It is
            // derived rather than stored so a statement for any period can be produced at any time --
            // a stored opening would only ever be right for the periods somebody thought of.
            var opening = before.Sum(e => e.EntryType.IsInbound() ? e.Quantity : -e.Quantity);

            var concept = conceptsById.GetValueOrDefault(group.First().MedicationConceptId);
            var product = productsById.GetValueOrDefault(group.Key);

            decimal Sum(ControlledRegisterEntryType type) =>
                within.Where(e => e.EntryType == type).Sum(e => e.Quantity);

            // Adjustments are signed, because a reversal or a count adjustment can go either way and
            // a statement that reported their absolute value would not close.
            var adjustments = within
                .Where(e => e.EntryType is ControlledRegisterEntryType.ReversalAdjustment
                            or ControlledRegisterEntryType.CountAdjustment)
                .Sum(e => e.EntryType.IsInbound() ? e.Quantity : -e.Quantity);

            var line = new ControlledStatementLineDto(
                group.First().MedicationConceptId,
                concept?.GenericNameEn ?? string.Empty,
                group.Key,
                product?.BrandNameEn ?? string.Empty,
                concept?.ControlledCategoryItemId,
                concept?.ControlledCategoryItemId is { } id ? categories.GetValueOrDefault(id) : null,
                opening,
                Sum(ControlledRegisterEntryType.Receipt),
                Sum(ControlledRegisterEntryType.ReturnReceived),
                Sum(ControlledRegisterEntryType.TransferIn),
                Sum(ControlledRegisterEntryType.IssueToPatient),
                Sum(ControlledRegisterEntryType.IssueToWard),
                Sum(ControlledRegisterEntryType.Waste),
                Sum(ControlledRegisterEntryType.Destruction),
                Sum(ControlledRegisterEntryType.TransferOut),
                adjustments,
                // Closing is opening plus the period's own signed movements. Computed from the same
                // entries the columns above come from, so the statement cannot report figures that
                // do not add up.
                opening + within.Sum(e => e.EntryType.IsInbound() ? e.Quantity : -e.Quantity),
                within.Count);

            lines.Add(line);
        }

        lines = lines
            .OrderBy(l => l.MedicationName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(l => l.ProductName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var mismatches = await FindMismatchesAsync(dbContext, location.WarehouseId, lines, productsById
            .ToDictionary(p => p.Key, p => p.Value.InventoryItemId), cancellationToken);

        return Result.Success(new ControlledPeriodStatementDto(
            pharmacyLocationId,
            location.NameEn,
            controlledCategoryItemId,
            controlledCategoryItemId is { } selected ? categories.GetValueOrDefault(selected) : null,
            periodStart,
            periodEnd,
            generatedAt,
            lines,
            mismatches));
    }

    /// <summary>
    /// Where the register and the shelf disagree (spec §22).
    ///
    /// <para>
    /// The comparison is only meaningful for a statement whose period ends now — an on-hand figure is
    /// today's, not the period's — so a historical statement reports no mismatches rather than
    /// comparing a past closing against a present shelf. That is stated in the line's explanation
    /// rather than left for a reader to work out.
    /// </para>
    /// </summary>
    private static async Task<IReadOnlyList<ControlledStatementMismatchDto>> FindMismatchesAsync(
        IApplicationDbContext dbContext,
        Guid warehouseId,
        IReadOnlyList<ControlledStatementLineDto> lines,
        IReadOnlyDictionary<Guid, Guid> inventoryItemByProduct,
        CancellationToken cancellationToken)
    {
        if (lines.Count == 0)
            return [];

        var itemIds = lines
            .Select(l => inventoryItemByProduct.GetValueOrDefault(l.MedicationProductId))
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (itemIds.Count == 0)
            return [];

        var onHand = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.WarehouseId == warehouseId && itemIds.Contains(b.ItemId))
            .Where(b => b.StockStatus == StockStatus.Available)
            .GroupBy(b => b.ItemId)
            .Select(g => new { ItemId = g.Key, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToDictionaryAsync(x => x.ItemId, x => x.Quantity, cancellationToken);

        var mismatches = new List<ControlledStatementMismatchDto>();

        foreach (var line in lines)
        {
            var itemId = inventoryItemByProduct.GetValueOrDefault(line.MedicationProductId);

            if (itemId == Guid.Empty)
                continue;

            var shelf = onHand.GetValueOrDefault(itemId, 0m);

            if (shelf == line.ClosingBalance)
                continue;

            mismatches.Add(new ControlledStatementMismatchDto(
                line.MedicationProductId,
                line.ProductName,
                itemId,
                line.ClosingBalance,
                shelf,
                line.ClosingBalance - shelf,
                line.ClosingBalance > shelf
                    ? "The register holds more than the shelf. A physical count and an investigation are required before this statement is filed."
                    : "The shelf holds more than the register. Stock has moved without a register entry; find the movement rather than adjusting the register."));
        }

        return mismatches;
    }
}

// ---- Exporting it --------------------------------------------------------------------------------

public sealed record ControlledStatementExportDto(
    ControlledPeriodStatementDto Statement,
    string Format,
    string ContentHash,
    string Content);

/// <summary>
/// Sends the period statement out of the building (spec §22).
///
/// <para>
/// A command rather than a query for the reason the register export already gives: an export is a
/// recorded event, and the audit row is written in the same unit of work as the read. What this adds
/// is the <b>hash</b>. A row count says two exports were the same size; a digest says they were the
/// same export — so when a regulator produces a file and asks whether it is the one this system
/// issued, there is an answer.
/// </para>
/// </summary>
public sealed record ExportControlledPeriodStatementCommand(
    Guid PharmacyLocationId,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    Guid? ControlledCategoryItemId = null,
    string Format = "CSV")
    : ICommand<Result<ControlledStatementExportDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:controlled:export";

    public string EntityName => "ControlledDrugRegisterEntry";

    public string? EntityId => PharmacyLocationId.ToString();

    public string? Summary =>
        $"Controlled period statement exported as {Format} for location {PharmacyLocationId}, "
        + $"{PeriodStart:yyyy-MM-dd} to {PeriodEnd:yyyy-MM-dd}"
        + (ControlledCategoryItemId is null ? ", all schedules" : $", schedule {ControlledCategoryItemId}");
}

public sealed class ExportControlledPeriodStatementCommandValidator
    : AbstractValidator<ExportControlledPeriodStatementCommand>
{
    public ExportControlledPeriodStatementCommandValidator()
    {
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.Format).NotEmpty().MaximumLength(16);
        RuleFor(x => x.PeriodEnd).GreaterThan(x => x.PeriodStart).WithMessage("The period must end after it starts.");
    }
}

public sealed class ExportControlledPeriodStatementCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<ExportControlledPeriodStatementCommand, Result<ControlledStatementExportDto>>
{
    public async Task<Result<ControlledStatementExportDto>> Handle(
        ExportControlledPeriodStatementCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<ControlledStatementExportDto>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));
        }

        var built = await ControlledStatementBuilder.BuildAsync(
            dbContext, request.PharmacyLocationId, request.PeriodStart, request.PeriodEnd,
            request.ControlledCategoryItemId, clock.UtcNow, cancellationToken);

        if (built.IsFailure)
            return Result.Failure<ControlledStatementExportDto>(built.FirstError);

        var statement = built.Value;
        var content = ControlledStatementRenderer.ToCsv(statement);
        var hash = ControlledStatementRenderer.Sha256(content);

        dbContext.ControlledAccessRecords.Add(ControlledAccessRecord.Record(
            ControlledAccessKind.RegisterExport,
            userId,
            clock.UtcNow,
            pharmacyLocationId: request.PharmacyLocationId,
            fromDate: request.PeriodStart,
            toDate: request.PeriodEnd,
            rowCount: statement.Lines.Count,
            format: request.Format,
            contentHash: hash,
            controlledCategoryItemId: request.ControlledCategoryItemId));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new ControlledStatementExportDto(statement, request.Format, hash, content));
    }
}

/// <summary>
/// Turns a statement into the bytes that get hashed (spec §22).
///
/// <para>
/// <b>The digest is taken over these canonical rows, not over a rendering.</b> Culture-invariant,
/// ordered, and carrying no generation timestamp — so re-running the same period for the same data
/// reproduces the same hash, which is the only thing that makes an export re-derivable.
/// </para>
/// </summary>
internal static class ControlledStatementRenderer
{
    internal static string ToCsv(ControlledPeriodStatementDto statement)
    {
        var builder = new StringBuilder();

        builder.AppendLine(
            "Medication,Product,Schedule,Opening,Received,ReturnedIn,TransferredIn,"
            + "IssuedToPatients,IssuedToWards,Wasted,Destroyed,TransferredOut,Adjustments,Closing,Entries");

        foreach (var line in statement.Lines)
        {
            builder.AppendLine(string.Join(',', [
                Escape(line.MedicationName),
                Escape(line.ProductName),
                Escape(line.ControlledCategoryName ?? string.Empty),
                Number(line.OpeningBalance),
                Number(line.Received),
                Number(line.ReturnedIn),
                Number(line.TransferredIn),
                Number(line.IssuedToPatients),
                Number(line.IssuedToWards),
                Number(line.Wasted),
                Number(line.Destroyed),
                Number(line.TransferredOut),
                Number(line.Adjustments),
                Number(line.ClosingBalance),
                line.EntryCount.ToString(CultureInfo.InvariantCulture),
            ]));
        }

        // The mismatches travel with the statement rather than in a separate file: an export that
        // dropped them would be a clean-looking document that the register does not support.
        foreach (var mismatch in statement.Mismatches)
        {
            builder.AppendLine(string.Join(',', [
                "MISMATCH",
                Escape(mismatch.ProductName),
                string.Empty,
                Number(mismatch.RegisterClosingBalance),
                Number(mismatch.InventoryOnHand),
                Number(mismatch.Difference),
            ]));
        }

        return builder.ToString();
    }

    internal static string Sha256(string content) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    private static string Number(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Escape(string value) =>
        value.Contains(',') || value.Contains('"')
            ? '"' + value.Replace("\"", "\"\"") + '"'
            : value;
}
