using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.StartCycleCount;

/// <summary>
/// ResnapshotExpectedQuantities re-reads current ledger balances into each line's ExpectedQuantity
/// before flipping to InProgress -- useful if enough time passed since Create that stock has moved.
/// Defaults to false: a straight status transition that keeps the original snapshot.
/// </summary>
public sealed record StartCycleCountCommand(Guid Id, bool ResnapshotExpectedQuantities = false)
    : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:cycle-counts:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.CycleCount;

    public string EntityName => "CycleCount";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Cycle count {Id} started";
}
