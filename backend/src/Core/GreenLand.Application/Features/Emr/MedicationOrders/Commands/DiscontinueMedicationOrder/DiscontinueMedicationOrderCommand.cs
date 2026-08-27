using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Commands.DiscontinueMedicationOrder;

public sealed record DiscontinueMedicationOrderCommand(Guid Id, string Reason, Guid? ReasonItemId = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:medications:write";
}
