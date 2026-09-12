using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.RecordCycleCountLines;

public sealed record RecordCycleCountLineInput(Guid LineId, decimal CountedQuantity);

/// <summary>
/// Batch count-sheet entry: updates one or more lines' CountedQuantity in a single call so the UI
/// can save a whole count sheet page at once rather than one request per row.
/// </summary>
public sealed record RecordCycleCountLinesCommand(
    Guid Id, IReadOnlyList<RecordCycleCountLineInput> Lines) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:cycle-counts:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.CycleCount;

    public string EntityName => "CycleCount";

    public string? EntityId => Id.ToString();

    public string? Summary => $"{Lines.Count} line(s) recorded on cycle count {Id}";
}
