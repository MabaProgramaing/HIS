using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Items;

/// <summary>
/// The checks that have to pass before an item's GTIN or UDI is written, shared by create and update
/// so the two cannot drift into disagreeing about what a valid identifier is.
///
/// <see cref="Item.SetGlobalIdentifiers"/> throws on a bad GTIN, which is right for the domain — an
/// invalid identifier must not be constructible — but an exception surfaces to the caller as a 500.
/// This turns the same rules into a <see cref="Result"/> first, so a mistyped GTIN comes back as the
/// validation error it is.
/// </summary>
public static class ItemGlobalIdentifierGuard
{
    /// <summary>
    /// Validates the identifiers and, on success, hands back the normalised GTIN to store.
    /// <paramref name="excludingItemId"/> is the item being updated, excluded from the uniqueness
    /// check so re-saving an item without changing its GTIN does not collide with itself.
    /// </summary>
    public static async Task<Result<string?>> ResolveAsync(
        IApplicationDbContext dbContext,
        string? gtin,
        string? udiDeviceIdentifier,
        UdiIssuingAgency? udiIssuingAgency,
        Guid? excludingItemId,
        CancellationToken cancellationToken)
    {
        var hasDeviceIdentifier = !string.IsNullOrWhiteSpace(udiDeviceIdentifier);

        if (hasDeviceIdentifier != udiIssuingAgency.HasValue)
        {
            return Result.Failure<string?>(Error.Validation(
                "Item.IncompleteUdi",
                "A UDI device identifier and its issuing agency must be given together."));
        }

        if (string.IsNullOrWhiteSpace(gtin))
            return Result.Success<string?>(null);

        var normalised = Gs1CheckDigit.NormaliseGtin(gtin);

        if (normalised is null)
        {
            return Result.Failure<string?>(Error.Validation(
                "Item.InvalidGtin",
                $"'{gtin.Trim()}' is not a valid GTIN: 8, 12, 13 or 14 digits ending in a GS1 check digit."));
        }

        var taken = await dbContext.Items.AsNoTracking()
            .AnyAsync(
                i => i.Gtin == normalised && (excludingItemId == null || i.Id != excludingItemId),
                cancellationToken);

        if (taken)
        {
            return Result.Failure<string?>(Error.Conflict(
                "Item.GtinTaken",
                $"GTIN '{normalised}' already identifies another item."));
        }

        return Result.Success<string?>(normalised);
    }
}
