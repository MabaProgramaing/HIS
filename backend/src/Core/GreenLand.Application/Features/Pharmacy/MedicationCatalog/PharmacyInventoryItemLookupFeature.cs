using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.MedicationCatalog;

public sealed record PharmacyInventoryItemDto(
    Guid Id,
    string Code,
    string Name,
    string? ArabicName,
    bool LotTrackingRequired,
    bool ExpiryTrackingRequired,
    bool AlreadyLinked);

/// <summary>
/// Finds the Inventory stock item a pharmaceutical product will be dispensed from (spec §5.2, §8).
/// Scoped to drug-type items and gated by a pharmacy permission, so linking a product does not
/// require handing a pharmacist a general Inventory grant (spec §47). Read-only by construction --
/// pharmacy never writes to the item master.
/// </summary>
public sealed record SearchPharmacyInventoryItemsQuery(string? Search, bool IncludeLinked = false, int Limit = 20)
    : IQuery<Result<IReadOnlyList<PharmacyInventoryItemDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:products:read";
}

public sealed class SearchPharmacyInventoryItemsQueryValidator : AbstractValidator<SearchPharmacyInventoryItemsQuery>
{
    public SearchPharmacyInventoryItemsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

public sealed class SearchPharmacyInventoryItemsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchPharmacyInventoryItemsQuery, Result<IReadOnlyList<PharmacyInventoryItemDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyInventoryItemDto>>> Handle(
        SearchPharmacyInventoryItemsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Items.AsNoTracking()
            .Where(i => i.IsActive && i.Type == ItemType.Drug);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(i =>
                i.Code.ToLower().Contains(term)
                || i.Name.ToLower().Contains(term)
                || (i.ArabicName != null && i.ArabicName.ToLower().Contains(term))
                || (i.Barcode != null && i.Barcode.ToLower().Contains(term)));
        }

        // An item already backing a product is hidden by default: picking it would only produce the
        // "already linked" conflict the save enforces.
        if (!request.IncludeLinked)
            query = query.Where(i => !dbContext.MedicationProducts.Any(p => p.InventoryItemId == i.Id));

        var rows = await query
            .OrderBy(i => i.Name)
            .Take(request.Limit)
            .Select(i => new PharmacyInventoryItemDto(
                i.Id,
                i.Code,
                i.Name,
                i.ArabicName,
                i.LotTrackingRequired,
                i.ExpiryTrackingRequired,
                dbContext.MedicationProducts.Any(p => p.InventoryItemId == i.Id)))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PharmacyInventoryItemDto>>(rows);
    }
}
