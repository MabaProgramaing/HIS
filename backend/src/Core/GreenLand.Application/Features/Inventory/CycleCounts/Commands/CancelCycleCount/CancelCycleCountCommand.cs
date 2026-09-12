using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.CancelCycleCount;

public sealed record CancelCycleCountCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:cycle-counts:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.CycleCount;
}
