using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Commands.AdvanceClinicalOrderStatus;

/// <summary>Covers the simple forward transitions only (Accepted/Scheduled/InProgress/Completed/Resulted) -- Cancel/Discontinue are separate commands since they require a reason.</summary>
public sealed record AdvanceClinicalOrderStatusCommand(Guid Id, OrderStatus TargetStatus) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:orders:write";
}
