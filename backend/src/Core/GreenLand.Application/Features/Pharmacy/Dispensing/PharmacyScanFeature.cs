using System.Text.RegularExpressions;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Dispensing;

// ---- Handheld scan (HIS-067) ----------------------------------------------------------------------
//
// One endpoint for whatever a pharmacy handheld scans: a dispense label (HIS-053), a ward delivery
// manifest (its cycle-fill key, printed on the manifest), or a controlled-drug register location
// (the location's code, on the cupboard). The code says which it is -- a manifest key has one
// shape, a register location is a catalogued code, and anything else is read as a label -- so the
// page in the technician's hand needs no mode switch between "what am I scanning" and "scan".
// Each resolution is its own query with its own permission; this one only routes.

public static class PharmacyScanKinds
{
    public const string DispenseLine = "dispense-line";
    public const string Manifest = "manifest";
    public const string RegisterLocation = "register-location";
}

public sealed record ManifestScanLineDto(
    Guid DispenseId,
    string DispenseNumber,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    string? BedCode,
    string MedicationDisplay,
    string ProductName,
    decimal Quantity,
    string? LotNumber,
    bool Delivered);

/// <summary>A ward delivery manifest read back from its key: the fills it made and which have reached the ward.</summary>
public sealed record ManifestScanDto(
    string ManifestKey,
    Guid? WardId,
    string? WardName,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    DateTimeOffset WindowStart,
    int DeliveredCount,
    IReadOnlyList<ManifestScanLineDto> Lines);

public sealed record RegisterLocationProductDto(
    Guid MedicationProductId,
    string ProductBrandName,
    Guid MedicationConceptId,
    string MedicationName,
    Guid? StockLotId,
    string? LotNumber,
    decimal ExpectedBalance,
    DateTimeOffset? LastCountedAt);

/// <summary>A controlled-drug register location read back from its code: every product the register holds there, with the balance the register expects.</summary>
public sealed record RegisterLocationScanDto(
    Guid PharmacyLocationId,
    string Code,
    string Name,
    bool AllowsControlledDrugs,
    IReadOnlyList<RegisterLocationProductDto> Products);

public sealed record PharmacyScanResolutionDto(
    string Kind,
    DispenseScanResolutionDto? DispenseLine,
    ManifestScanDto? Manifest,
    RegisterLocationScanDto? RegisterLocation);

/// <summary>Routes a scanned code to the resolution its shape calls for. Signed-in is the only requirement here; each resolution carries its own permission.</summary>
public sealed record ResolvePharmacyScanQuery(string Code) : IQuery<Result<PharmacyScanResolutionDto>>, ISelfScopedRequest;

public sealed partial class ResolvePharmacyScanQueryHandler(ISender sender, IApplicationDbContext dbContext)
    : IRequestHandler<ResolvePharmacyScanQuery, Result<PharmacyScanResolutionDto>>
{
    [GeneratedRegex("^CF-[0-9A-F]{8}-[0-9]{12}$", RegexOptions.IgnoreCase)]
    private static partial Regex ManifestKeyPattern();

    public async Task<Result<PharmacyScanResolutionDto>> Handle(ResolvePharmacyScanQuery request, CancellationToken cancellationToken)
    {
        var code = (request.Code ?? string.Empty).Trim();

        if (code.Length == 0)
            return Result.Failure<PharmacyScanResolutionDto>(Error.Validation("PharmacyScan.Empty", "Nothing was scanned."));

        if (ManifestKeyPattern().IsMatch(code))
        {
            var manifest = await sender.Send(new ResolveManifestScanQuery(code.ToUpperInvariant()), cancellationToken);
            return manifest.IsSuccess
                ? Result.Success(new PharmacyScanResolutionDto(PharmacyScanKinds.Manifest, null, manifest.Value, null))
                : Result.Failure<PharmacyScanResolutionDto>(manifest.Errors);
        }

        // A register location is only ever its catalogued code; look before asking, so a label
        // serial that happens to look like a code is not refused for want of a controlled-drug permission.
        var upper = code.ToUpperInvariant();
        var isLocation = await dbContext.PharmacyLocations.AsNoTracking()
            .AnyAsync(l => l.Code.ToUpper() == upper, cancellationToken);

        if (isLocation)
        {
            var location = await sender.Send(new ResolveRegisterLocationScanQuery(upper), cancellationToken);
            return location.IsSuccess
                ? Result.Success(new PharmacyScanResolutionDto(PharmacyScanKinds.RegisterLocation, null, null, location.Value))
                : Result.Failure<PharmacyScanResolutionDto>(location.Errors);
        }

        var line = await sender.Send(new ResolveDispenseScanQuery(code), cancellationToken);
        return line.IsSuccess
            ? Result.Success(new PharmacyScanResolutionDto(PharmacyScanKinds.DispenseLine, line.Value, null, null))
            : Result.Failure<PharmacyScanResolutionDto>(line.Errors);
    }
}

// ---- Manifest ------------------------------------------------------------------------------------

public sealed record ResolveManifestScanQuery(string ManifestKey) : IQuery<Result<ManifestScanDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispensing:read";
}

public sealed class ResolveManifestScanQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ResolveManifestScanQuery, Result<ManifestScanDto>>
{
    public async Task<Result<ManifestScanDto>> Handle(ResolveManifestScanQuery request, CancellationToken cancellationToken)
    {
        var key = request.ManifestKey.Trim().ToUpperInvariant();
        var note = CycleFillPlanner.ManifestNote(key);

        // The fills a cycle fill made carry the manifest note (CycleFillFeature replays by it too).
        var dispenses = await dbContext.Dispenses.AsNoTracking()
            .Where(d => d.Notes == note)
            .Select(d => new
            {
                d.Id,
                d.Number,
                d.PatientId,
                d.PharmacyLocationId,
                d.PharmacyOrderId,
                d.CreatedAt,
                Delivered = d.DeliveredAt != null,
                MedicationDisplay = dbContext.PharmacyOrders.Where(o => o.Id == d.PharmacyOrderId).Select(o => o.MedicationDisplay).First(),
                Patient = dbContext.Patients.Where(p => p.Id == d.PatientId).Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName }).First(),
                Bed = dbContext.Admissions
                    .Where(a => a.PatientId == d.PatientId && a.Status == AdmissionStatus.Active)
                    .Select(a => dbContext.Beds.Where(b => b.Id == a.BedId).Select(b => b.Code).First())
                    .FirstOrDefault(),
                Lines = dbContext.DispenseLines.Where(l => l.DispenseId == d.Id)
                    .Select(l => new
                    {
                        l.Quantity,
                        l.LotNumber,
                        ProductName = dbContext.MedicationProducts.Where(p => p.Id == l.MedicationProductId).Select(p => p.BrandNameEn).First(),
                    })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        if (dispenses.Count == 0)
            return Result.Failure<ManifestScanDto>(Error.NotFound("Manifest.NotFound", $"No cycle fill is keyed {key}."));

        var locationId = dispenses[0].PharmacyLocationId;
        var locationName = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == locationId).Select(l => l.NameEn).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        // The key carries the ward's first eight hex digits and the window start; a prefix is not a
        // translatable predicate, so the (small) ward table is matched in memory.
        var wardPrefix = key.Substring(3, 8);
        var wards = await dbContext.Wards.AsNoTracking().Select(w => new { w.Id, w.NameEn }).ToListAsync(cancellationToken);
        var ward = wards.FirstOrDefault(w => w.Id.ToString("N").StartsWith(wardPrefix, StringComparison.OrdinalIgnoreCase));
        var windowStart = DateTimeOffset.ParseExact(key[^12..], "yyyyMMddHHmm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal);

        var lines = dispenses
            .OrderBy(d => d.Number)
            .Select(d => new ManifestScanLineDto(
                d.Id, d.Number, d.PatientId,
                $"{d.Patient.FirstName} {d.Patient.LastName}".Trim(), d.Patient.Mrn, d.Bed, d.MedicationDisplay,
                d.Lines.FirstOrDefault()?.ProductName ?? string.Empty,
                d.Lines.Sum(l => l.Quantity),
                d.Lines.FirstOrDefault()?.LotNumber,
                d.Delivered))
            .ToList();

        return Result.Success(new ManifestScanDto(
            key, ward?.Id, ward?.NameEn, locationId, locationName, windowStart, lines.Count(l => l.Delivered), lines));
    }
}

// ---- Register location ---------------------------------------------------------------------------

public sealed record ResolveRegisterLocationScanQuery(string Code) : IQuery<Result<RegisterLocationScanDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:controlled:read";
}

public sealed class ResolveRegisterLocationScanQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ResolveRegisterLocationScanQuery, Result<RegisterLocationScanDto>>
{
    public async Task<Result<RegisterLocationScanDto>> Handle(ResolveRegisterLocationScanQuery request, CancellationToken cancellationToken)
    {
        var upper = request.Code.Trim().ToUpperInvariant();
        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Code.ToUpper() == upper)
            .Select(l => new { l.Id, l.Code, l.NameEn, l.AllowsControlledDrugs })
            .FirstOrDefaultAsync(cancellationToken);

        if (location is null)
            return Result.Failure<RegisterLocationScanDto>(Error.NotFound("PharmacyLocation.NotFound", $"No pharmacy location is coded {upper}."));

        // The register at this location, folded per product and lot. Summed after materialising for
        // the same reason ControlledBalance does: the SQLite provider the tests use.
        var entries = await dbContext.ControlledDrugRegisterEntries.AsNoTracking()
            .Where(e => e.PharmacyLocationId == location.Id)
            .Select(e => new { e.MedicationProductId, e.MedicationConceptId, e.StockLotId, e.EntryType, e.Quantity })
            .ToListAsync(cancellationToken);

        var groups = entries
            .GroupBy(e => (e.MedicationProductId, e.MedicationConceptId, e.StockLotId))
            .Select(g => new { g.Key.MedicationProductId, g.Key.MedicationConceptId, g.Key.StockLotId, Balance = g.Sum(e => e.EntryType.IsInbound() ? e.Quantity : -e.Quantity) })
            .ToList();

        var productIds = groups.Select(g => g.MedicationProductId).Distinct().ToList();
        var conceptIds = groups.Select(g => g.MedicationConceptId).Distinct().ToList();
        var lotIds = groups.Where(g => g.StockLotId is not null).Select(g => g.StockLotId!.Value).Distinct().ToList();

        var products = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.BrandNameEn }).ToDictionaryAsync(p => p.Id, p => p.BrandNameEn, cancellationToken);
        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id)).Select(c => new { c.Id, c.GenericNameEn }).ToDictionaryAsync(c => c.Id, c => c.GenericNameEn, cancellationToken);
        var lots = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id)).Select(l => new { l.Id, l.LotNumber }).ToDictionaryAsync(l => l.Id, l => l.LotNumber, cancellationToken);
        var counts = (await dbContext.ControlledDrugReconciliations.AsNoTracking()
            .Where(r => r.PharmacyLocationId == location.Id && productIds.Contains(r.MedicationProductId))
            .Select(r => new { r.MedicationProductId, r.StockLotId, r.PeriodEnd })
            .ToListAsync(cancellationToken))
            .GroupBy(r => (r.MedicationProductId, r.StockLotId))
            .ToDictionary(g => g.Key, g => g.Max(r => r.PeriodEnd));

        var rows = groups
            .Select(g => new RegisterLocationProductDto(
                g.MedicationProductId,
                products.GetValueOrDefault(g.MedicationProductId) ?? string.Empty,
                g.MedicationConceptId,
                concepts.GetValueOrDefault(g.MedicationConceptId) ?? string.Empty,
                g.StockLotId,
                g.StockLotId is { } lotId ? lots.GetValueOrDefault(lotId) : null,
                g.Balance,
                counts.TryGetValue((g.MedicationProductId, g.StockLotId), out var lastCount) ? lastCount : null))
            .OrderBy(r => r.MedicationName).ThenBy(r => r.ProductBrandName).ThenBy(r => r.LotNumber)
            .ToList();

        return Result.Success(new RegisterLocationScanDto(location.Id, location.Code, location.NameEn, location.AllowsControlledDrugs, rows));
    }
}
