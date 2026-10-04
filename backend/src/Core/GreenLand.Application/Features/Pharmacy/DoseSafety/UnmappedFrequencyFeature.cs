using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.DoseSafety;

/// <summary>
/// The orders whose frequency a dose check cannot read (spec §20; HIS-105).
///
/// <para>
/// HIS-088 built the per-day dose limit and could not evaluate it, because frequency reached pharmacy
/// as text. HIS-105 gave the frequency catalogue its dosing semantics, which closes that for orders
/// whose prescriber picked a catalogue item that somebody has defined. This report is the other half:
/// the orders where one of those two things is missing.
/// </para>
///
/// <para>
/// It exists because the alternative is silence. A per-day limit that cannot be evaluated returns
/// <c>CannotEvaluate</c> rather than passing, so nothing is waved through — but a pharmacist reading
/// one order sees only that one order's outcome, and nobody sees the shape of the gap. Three
/// distinct causes are named separately, because the fix for each is a different person's job.
/// </para>
/// </summary>
public enum UnmappedFrequencyReason
{
    /// <summary>The order carries frequency text and no catalogue item. The prescribing screen or the
    /// EMR feed is what has to change; pharmacy cannot infer the code from the words.</summary>
    NoFrequencyItem = 1,

    /// <summary>The catalogue item exists but nobody has said what it means. An administrator fills
    /// this in once and every order citing it becomes checkable.</summary>
    NoDefinition = 2,

    /// <summary>An as-needed frequency with no maximum a day. The ceiling depends on the medicine, so
    /// it is a clinical decision rather than a data-entry omission.</summary>
    AsNeededWithoutACeiling = 3,
}

public sealed record UnmappedFrequencyRowDto(
    Guid PharmacyOrderId,
    Guid PatientId,
    string MedicationDisplay,
    string? FrequencyDisplay,
    Guid? FrequencyItemId,
    string? FrequencyCode,
    UnmappedFrequencyReason Reason,
    PharmacyOrderStatus Status,
    DateOnly StartDate);

/// <summary>
/// Open orders only by default: a closed order's dose check is history, and a report that lists every
/// order ever written is one nobody opens twice.
/// </summary>
public sealed record UnmappedFrequencyQuery(bool IncludeClosed = false, int PageNumber = 1, int PageSize = 50)
    : IQuery<Result<PagedResult<UnmappedFrequencyRowDto>>>, IRequirePermission
{
    // The same permission the dose calculations themselves read under: this report is about those
    // checks, and a second permission for one list would be a role-model change nobody asked for.
    public string PermissionCode => "pharmacy:dose-calculations:read";
}

public sealed class UnmappedFrequencyQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<UnmappedFrequencyQuery, Result<PagedResult<UnmappedFrequencyRowDto>>>
{
    public async Task<Result<PagedResult<UnmappedFrequencyRowDto>>> Handle(
        UnmappedFrequencyQuery request, CancellationToken cancellationToken)
    {
        var orders = dbContext.PharmacyOrders.AsNoTracking().Where(o => o.IsCurrentVersion);

        if (!request.IncludeClosed)
        {
            orders = orders.Where(o => o.Status != PharmacyOrderStatus.Cancelled
                                       && o.Status != PharmacyOrderStatus.Discontinued
                                       && o.Status != PharmacyOrderStatus.Dispensed);
        }

        // Left-joined in one pass rather than a lookup per order: the report's whole job is to be
        // cheap enough that somebody leaves it open.
        var rows = orders
            .Select(o => new
            {
                Order = o,
                Definition = dbContext.FrequencyDefinitions.AsNoTracking()
                    .FirstOrDefault(f => f.ClinicalCatalogItemId == o.FrequencyItemId),
                Code = dbContext.ClinicalCatalogItems.AsNoTracking()
                    .Where(i => i.Id == o.FrequencyItemId)
                    .Select(i => i.Code)
                    .FirstOrDefault(),
            })
            .Where(x => x.Order.FrequencyItemId == null
                        || x.Definition == null
                        || (x.Definition.IsAsNeeded && x.Definition.MaxAdministrationsPerDay == null));

        var total = await rows.CountAsync(cancellationToken);

        var page = await rows
            .OrderBy(x => x.Order.StartDate)
            .ThenBy(x => x.Order.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var items = page
            .Select(x => new UnmappedFrequencyRowDto(
                x.Order.Id,
                x.Order.PatientId,
                x.Order.MedicationDisplay,
                x.Order.FrequencyDisplay,
                x.Order.FrequencyItemId,
                x.Code,
                Reason(x.Order.FrequencyItemId, x.Definition),
                x.Order.Status,
                x.Order.StartDate))
            .ToList();

        return Result.Success(new PagedResult<UnmappedFrequencyRowDto>(
            items, total, request.PageNumber, request.PageSize));
    }

    private static UnmappedFrequencyReason Reason(Guid? itemId, Domain.Entities.Emr.FrequencyDefinition? definition) =>
        itemId is null
            ? UnmappedFrequencyReason.NoFrequencyItem
            : definition is null
                ? UnmappedFrequencyReason.NoDefinition
                : UnmappedFrequencyReason.AsNeededWithoutACeiling;
}
