using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.OrderSets.Commands;

// Authoring an order set is administration, not clinical work, so these carry the manage
// permission; using a published set at the bedside only needs emr:orders:write (spec §58).

public sealed record CreateOrderSetDraftCommand(
    string Name,
    string? NameAr = null,
    Guid? SpecialtyItemId = null,
    string? Specialty = null,
    Guid? IndicationDiagnosisId = null,
    string? Indication = null,
    string? Description = null,
    Guid? SupersedesOrderSetId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:order-sets:manage";
}

public sealed record UpdateOrderSetDraftCommand(
    Guid Id,
    string Name,
    string? NameAr,
    Guid? SpecialtyItemId,
    string? Specialty,
    Guid? IndicationDiagnosisId,
    string? Indication,
    string? Description) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:order-sets:manage";
}

public sealed record AddOrderSetItemCommand(
    Guid OrderSetId,
    OrderType OrderType,
    OrderPriority DefaultPriority,
    Guid? LabTestDefinitionId = null,
    Guid? RadiologyStudyDefinitionId = null,
    Guid? ProcedureDefinitionId = null,
    string? OrderableName = null,
    string? DefaultInstructions = null,
    bool SelectedByDefault = true) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:order-sets:manage";
}

public sealed record RemoveOrderSetItemCommand(Guid OrderSetId, Guid ItemId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:order-sets:manage";
}

public sealed record PublishOrderSetCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:order-sets:manage";
}

public sealed record RetireOrderSetCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:order-sets:manage";
}

/// <summary>
/// Copies a published set into a fresh draft at the next version number, so editing never mutates
/// what clinicians have already ordered from (spec §58).
/// </summary>
public sealed record ReviseOrderSetCommand(Guid Id) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:order-sets:manage";
}

public sealed record AddOrderFavouriteCommand(
    OrderType OrderType,
    OrderPriority DefaultPriority,
    Guid? LabTestDefinitionId = null,
    Guid? RadiologyStudyDefinitionId = null,
    Guid? ProcedureDefinitionId = null,
    string? OrderableName = null,
    string? DefaultInstructions = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:orders:write";
}

public sealed record RemoveOrderFavouriteCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:orders:write";
}
