using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Commands.AdvanceMedicationOrderStatus;

/// <summary>Covers Hold/Resume/Complete only -- Discontinue is a separate command since it requires a reason.</summary>
public sealed record AdvanceMedicationOrderStatusCommand(Guid Id, MedicationOrderStatus TargetStatus) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:medications:write";
}
