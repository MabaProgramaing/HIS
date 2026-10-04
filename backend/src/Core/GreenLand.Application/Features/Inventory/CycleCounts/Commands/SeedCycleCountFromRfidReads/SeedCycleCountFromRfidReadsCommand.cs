using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.SeedCycleCountFromRfidReads;

/// <summary>
/// Turns what a portal saw into a count sheet (spec §26, RFID as an input to counting).
///
/// Every registered, bound tag read at the location inside the window counts as one unit seen of
/// whatever it is bound to. Those sightings are rolled up per item / lot / serial and written as the
/// counted quantity of the matching count line, so the people doing the count only have to confirm
/// what the portal did not see or saw more of than expected -- the exceptions -- instead of scanning
/// every shelf.
///
/// <paramref name="LocationId"/> is optional: with it, only reads at that location count; without
/// it, every read in the count's warehouse does. The window is closed on both ends.
///
/// Re-seeding the same window is idempotent -- the counted quantity is set, not added to, and a line
/// is matched before it is created -- so a second run after more reads have arrived simply replaces
/// the earlier picture with the fuller one.
/// </summary>
public sealed record SeedCycleCountFromRfidReadsCommand(
    Guid Id,
    Guid? LocationId,
    DateTimeOffset From,
    DateTimeOffset To) : ICommand<Result<RfidSeedResultDto>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:cycle-counts:write";

    public string EntityName => "CycleCount";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.CycleCount;
}

/// <summary>A tag the portal saw that could not be turned into a count line, and why.</summary>
public sealed record RfidSeedExceptionDto(
    string Epc,
    RfidSeedExceptionReason Reason,
    int ReadCount,
    DateTimeOffset LastReadAt);

public enum RfidSeedExceptionReason
{
    /// <summary>No tag with this EPC has been registered.</summary>
    UnknownTag = 1,

    /// <summary>The tag is registered but bound to no item, so a sighting of it counts nothing.</summary>
    UnboundTag = 2,

    /// <summary>The tag was retired (its item consumed, or the tag replaced) yet a reader still sees it.</summary>
    RetiredTag = 3,
}

public sealed record RfidSeedResultDto(
    int ReadsInWindow,
    int TagsMatched,
    int LinesUpdated,
    int LinesAdded,
    IReadOnlyList<RfidSeedExceptionDto> Exceptions);
