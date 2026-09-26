using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.CancelCycleCount;

public sealed record CancelCycleCountCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:cycle-counts:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.CycleCount;

    public string EntityName => "CycleCount";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Cycle count {Id} cancelled";
}
