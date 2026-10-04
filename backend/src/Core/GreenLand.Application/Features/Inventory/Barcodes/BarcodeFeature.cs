using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Barcodes;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record ItemBarcodeDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    string Code,
    BarcodeType Type,
    decimal UnitsPerScan,
    bool IsPrimary,
    bool IsActive,
    string? Notes);

public sealed record LabelTemplateDto(
    Guid Id,
    string Code,
    string Name,
    string? ArabicName,
    LabelPurpose Purpose,
    LabelSymbology Symbology,
    decimal WidthMm,
    decimal HeightMm,
    bool IncludeItemName,
    bool IncludeLotNumber,
    bool IncludeExpiryDate,
    bool IncludeQuantity,
    string? FooterText,
    bool IsDefault,
    bool IsActive);

/// <summary>
/// What one scan resolved to. The whole point of the endpoint: a GS1 code identifies the item, the
/// batch and the expiry together, and the caller should not have to make three round trips or ask a
/// nurse to key the batch by hand.
/// </summary>
public sealed record ScanResolutionDto(
    string RawCode,
    bool Resolved,
    Guid? ItemId,
    string? ItemCode,
    string? ItemName,
    string? ItemArabicName,
    decimal UnitsPerScan,
    string? Gtin,
    string? LotNumber,
    DateOnly? ExpiryDate,
    string? SerialNumber,
    Guid? StockLotId,
    bool LotIsRecallBlocked,
    bool LotIsExpired,
    IReadOnlyList<string> Warnings,
    string? Sscc = null,
    bool IsLogisticsUnit = false);

// ---- Resolve a scan --------------------------------------------------------------------------

public sealed record ResolveScanQuery(string Code) : IQuery<Result<ScanResolutionDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:barcodes:read";
}

/// <summary>
/// Turns a scanned string into an item, and where the code carries them, a batch and an expiry
/// (spec §26).
///
/// The lookup is deliberately layered. A GS1 code is parsed first, and its GTIN matched against
/// registered barcodes; if that fails the raw string is tried as a plain code; and
/// <see cref="Item.Barcode"/> is tried last so items registered before this feature still scan.
///
/// Where the code names a batch, the batch is looked up and <b>checked</b>: a recalled or expired lot
/// comes back flagged rather than silently resolving like any other. That check is the reason to scan
/// at all — a scan that resolves a recalled batch without saying so is worse than no scan, because it
/// carries the authority of the machine.
/// </summary>
public sealed class ResolveScanQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ResolveScanQuery, Result<ScanResolutionDto>>
{
    public async Task<Result<ScanResolutionDto>> Handle(ResolveScanQuery request, CancellationToken cancellationToken)
    {
        var raw = request.Code?.Trim() ?? string.Empty;

        if (raw.Length == 0)
            return Result.Failure<ScanResolutionDto>(Error.Validation("Scan.Empty", "Nothing was scanned."));

        var warnings = new List<string>();
        var gs1 = Gs1Parser.Parse(raw);

        if (gs1.UnrecognisedSegments.Count > 0)
        {
            warnings.Add(
                $"Part of the code was not recognised and has been ignored: {string.Join(", ", gs1.UnrecognisedSegments)}.");
        }

        // GTIN first, then the raw string, then the legacy item-level barcode.
        var candidates = new List<string>();

        // The GTIN can come from AI 01, or the whole scan can simply *be* a GTIN — a plain EAN-13 off
        // a unit carries no application identifiers at all, so the raw string is tried as one too.
        var scannedGtin = Gs1CheckDigit.NormaliseGtin(gs1.Gtin) ?? Gs1CheckDigit.NormaliseGtin(raw);

        if (gs1.Gtin is { Length: > 0 })
        {
            candidates.Add(gs1.Gtin);

            // A 14-digit GTIN is often printed as a 13-digit EAN with a leading zero.
            if (gs1.Gtin.Length == 14 && gs1.Gtin[0] == '0')
                candidates.Add(gs1.Gtin[1..]);
        }

        // Registered barcodes hold whatever form was printed, so every zero-padding of the same key
        // has to be tried: an item registered by its EAN-13 must still resolve from a GTIN-14 scan.
        foreach (var form in Gs1CheckDigit.EquivalentForms(scannedGtin))
        {
            if (!candidates.Contains(form))
                candidates.Add(form);
        }

        candidates.Add(raw);

        if (gs1.IsLogisticsUnit)
        {
            warnings.Add(
                $"This is a logistics label for pallet {gs1.Sscc}, not a product code. It identifies a "
                + "shipment rather than an item.");
        }

        var barcode = await dbContext.ItemBarcodes.AsNoTracking()
            .Where(b => b.IsActive && candidates.Contains(b.Code))
            .Select(b => new { b.ItemId, b.UnitsPerScan })
            .FirstOrDefaultAsync(cancellationToken);

        Guid? itemId = barcode?.ItemId;
        var unitsPerScan = barcode?.UnitsPerScan ?? 1m;

        // The item's own GTIN, which is stored normalised, so this is one exact comparison rather than
        // a search across the printed forms.
        if (itemId is null && scannedGtin is not null)
        {
            itemId = await dbContext.Items.AsNoTracking()
                .Where(i => i.Gtin == scannedGtin)
                .Select(i => (Guid?)i.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (itemId is null)
        {
            itemId = await dbContext.Items.AsNoTracking()
                .Where(i => i.Barcode != null && candidates.Contains(i.Barcode))
                .Select(i => (Guid?)i.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (itemId is null)
        {
            return Result.Success(new ScanResolutionDto(
                raw, false, null, null, null, null, 1m,
                scannedGtin ?? gs1.Gtin, gs1.LotNumber, gs1.ExpiryDate, gs1.SerialNumber,
                null, false, false, warnings, gs1.Sscc, gs1.IsLogisticsUnit));
        }

        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == itemId)
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .FirstAsync(cancellationToken);

        Guid? stockLotId = null;
        var recallBlocked = false;
        var expired = false;

        if (gs1.LotNumber is { Length: > 0 })
        {
            var lot = await dbContext.StockLots.AsNoTracking()
                .Where(l => l.ItemId == item.Id && l.LotNumber == gs1.LotNumber)
                .Select(l => new { l.Id, l.IsRecallBlocked, l.ExpiryDate })
                .FirstOrDefaultAsync(cancellationToken);

            if (lot is null)
            {
                warnings.Add($"Batch '{gs1.LotNumber}' is not on record for this item.");
            }
            else
            {
                stockLotId = lot.Id;
                recallBlocked = lot.IsRecallBlocked;

                if (recallBlocked)
                    warnings.Add("This batch is blocked by a recall and must not be issued.");

                var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

                if (lot.ExpiryDate is { } lotExpiry && lotExpiry < today)
                {
                    expired = true;
                    warnings.Add($"This batch expired on {lotExpiry:yyyy-MM-dd}.");
                }

                // The label and the record disagreeing about expiry is worth surfacing loudly: one of
                // the two is wrong, and acting on either without noticing is the failure mode.
                if (gs1.ExpiryDate is { } scanned && lot.ExpiryDate is { } recorded && scanned != recorded)
                {
                    warnings.Add(
                        $"The scanned expiry ({scanned:yyyy-MM-dd}) does not match the recorded expiry ({recorded:yyyy-MM-dd}).");
                }
            }
        }

        if (stockLotId is null && gs1.ExpiryDate is { } codeExpiry
            && codeExpiry < DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime))
        {
            expired = true;
            warnings.Add($"The scanned code carries an expiry of {codeExpiry:yyyy-MM-dd}, which has passed.");
        }

        return Result.Success(new ScanResolutionDto(
            raw, true, item.Id, item.Code, item.Name, item.ArabicName, unitsPerScan,
            scannedGtin ?? gs1.Gtin, gs1.LotNumber, gs1.ExpiryDate, gs1.SerialNumber,
            stockLotId, recallBlocked, expired, warnings, gs1.Sscc, gs1.IsLogisticsUnit));
    }
}

// ---- Barcode registration --------------------------------------------------------------------

public sealed record AddItemBarcodeCommand(
    Guid ItemId,
    string Code,
    BarcodeType Type = BarcodeType.Ean13,
    decimal UnitsPerScan = 1m,
    bool IsPrimary = false,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:barcodes:write";

    public string EntityName => "ItemBarcode";
}

/// <summary>
/// Registers another code for an item (spec §26). Items carry several in practice — a unit GTIN, a
/// carton code, and often a hospital-printed label — and a scanner has to resolve any of them.
/// </summary>
public sealed class AddItemBarcodeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddItemBarcodeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddItemBarcodeCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Barcode.InvalidItem", "The specified item does not exist."));

        var code = request.Code?.Trim() ?? string.Empty;

        var owner = await dbContext.ItemBarcodes.AsNoTracking()
            .Where(b => b.Code == code)
            .Select(b => (Guid?)b.ItemId)
            .FirstOrDefaultAsync(cancellationToken);

        if (owner is not null)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Barcode.AlreadyRegistered",
                owner == request.ItemId
                    ? "That code is already registered for this item."
                    : "That code is already registered to a different item; one code cannot mean two things."));
        }

        ItemBarcode barcode;

        try
        {
            barcode = ItemBarcode.Create(
                request.ItemId, code, request.Type, request.UnitsPerScan, request.IsPrimary, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Barcode.Invalid", ex.Message));
        }

        // Only one primary per item: the primary is what gets reprinted, and two candidates means
        // whichever the query happens to read first.
        if (request.IsPrimary)
        {
            var existingPrimaries = await dbContext.ItemBarcodes
                .Where(b => b.ItemId == request.ItemId && b.IsPrimary)
                .ToListAsync(cancellationToken);

            foreach (var previous in existingPrimaries)
                previous.ClearPrimary();
        }

        await unitOfWork.Repository<ItemBarcode>().AddAsync(barcode, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(barcode.Id);
    }
}

public sealed record DeactivateItemBarcodeCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:barcodes:write";

    public string EntityName => "ItemBarcode";

    public string? EntityId => Id.ToString();
}

/// <summary>
/// Retires a code without deleting it: a receipt booked against a code the supplier has since stopped
/// using still needs that code to resolve when someone reads the audit trail.
/// </summary>
public sealed class DeactivateItemBarcodeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<DeactivateItemBarcodeCommand, Result>
{
    public async Task<Result> Handle(DeactivateItemBarcodeCommand request, CancellationToken cancellationToken)
    {
        var barcode = await dbContext.ItemBarcodes.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);

        if (barcode is null)
            return Result.Failure(Error.NotFound("Barcode.NotFound", $"Barcode '{request.Id}' was not found."));

        barcode.Deactivate();
        barcode.ClearPrimary();

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record ListItemBarcodesQuery(Guid? ItemId = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<ItemBarcodeDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:barcodes:read";
}

public sealed class ListItemBarcodesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListItemBarcodesQuery, Result<IReadOnlyList<ItemBarcodeDto>>>
{
    public async Task<Result<IReadOnlyList<ItemBarcodeDto>>> Handle(
        ListItemBarcodesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ItemBarcodes.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(b => b.IsActive);

        if (request.ItemId is { } itemId)
            query = query.Where(b => b.ItemId == itemId);

        var rows = await (
            from b in query
            join i in dbContext.Items.AsNoTracking() on b.ItemId equals i.Id
            orderby b.IsPrimary descending, b.Code
            select new ItemBarcodeDto(
                b.Id, b.ItemId, i.Code, i.Name, i.ArabicName,
                b.Code, b.Type, b.UnitsPerScan, b.IsPrimary, b.IsActive, b.Notes))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ItemBarcodeDto>>(rows);
    }
}

// ---- Label templates -------------------------------------------------------------------------

public sealed record CreateLabelTemplateCommand(
    string Code,
    string Name,
    LabelPurpose Purpose,
    LabelSymbology Symbology,
    decimal WidthMm,
    decimal HeightMm,
    string? ArabicName = null,
    bool IncludeItemName = true,
    bool IncludeLotNumber = false,
    bool IncludeExpiryDate = false,
    bool IncludeQuantity = false,
    string? FooterText = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:labels:write";

    public string EntityName => "LabelTemplate";
}

public sealed class CreateLabelTemplateCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateLabelTemplateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateLabelTemplateCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code?.Trim().ToUpperInvariant() ?? string.Empty;

        if (await dbContext.LabelTemplates.AsNoTracking().AnyAsync(t => t.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("Label.DuplicateCode", "A template with that code already exists."));

        LabelTemplate template;

        try
        {
            template = LabelTemplate.Create(
                request.Code!, request.Name, request.Purpose, request.Symbology,
                request.WidthMm, request.HeightMm, request.ArabicName,
                request.IncludeItemName, request.IncludeLotNumber, request.IncludeExpiryDate,
                request.IncludeQuantity, request.FooterText);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Label.Invalid", ex.Message));
        }

        await unitOfWork.Repository<LabelTemplate>().AddAsync(template, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(template.Id);
    }
}

public sealed record SetDefaultLabelTemplateCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:labels:write";

    public string EntityName => "LabelTemplate";

    public string? EntityId => Id.ToString();
}

/// <summary>
/// Makes one template the default for its purpose. Defaults are per purpose, not global: a stock label
/// and a location label are never interchangeable, so one global default would be wrong for one of them.
/// </summary>
public sealed class SetDefaultLabelTemplateCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetDefaultLabelTemplateCommand, Result>
{
    public async Task<Result> Handle(SetDefaultLabelTemplateCommand request, CancellationToken cancellationToken)
    {
        var template = await dbContext.LabelTemplates.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (template is null)
            return Result.Failure(Error.NotFound("Label.NotFound", $"Template '{request.Id}' was not found."));

        if (!template.IsActive)
            return Result.Failure(Error.Conflict("Label.Inactive", "An inactive template cannot be the default."));

        var others = await dbContext.LabelTemplates
            .Where(t => t.Purpose == template.Purpose && t.IsDefault && t.Id != template.Id)
            .ToListAsync(cancellationToken);

        foreach (var other in others)
            other.ClearDefault();

        template.MarkDefault();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record ListLabelTemplatesQuery(LabelPurpose? Purpose = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<LabelTemplateDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:labels:read";
}

public sealed class ListLabelTemplatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLabelTemplatesQuery, Result<IReadOnlyList<LabelTemplateDto>>>
{
    public async Task<Result<IReadOnlyList<LabelTemplateDto>>> Handle(
        ListLabelTemplatesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LabelTemplates.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(t => t.IsActive);

        if (request.Purpose is { } purpose)
            query = query.Where(t => t.Purpose == purpose);

        var rows = await query
            .OrderBy(t => t.Purpose)
            .ThenByDescending(t => t.IsDefault)
            .ThenBy(t => t.Code)
            .Select(t => new LabelTemplateDto(
                t.Id, t.Code, t.Name, t.ArabicName, t.Purpose, t.Symbology, t.WidthMm, t.HeightMm,
                t.IncludeItemName, t.IncludeLotNumber, t.IncludeExpiryDate, t.IncludeQuantity,
                t.FooterText, t.IsDefault, t.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<LabelTemplateDto>>(rows);
    }
}
