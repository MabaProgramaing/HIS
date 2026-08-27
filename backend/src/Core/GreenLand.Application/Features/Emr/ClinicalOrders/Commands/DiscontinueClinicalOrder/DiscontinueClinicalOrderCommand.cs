using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Commands.DiscontinueClinicalOrder;

public sealed record DiscontinueClinicalOrderCommand(Guid Id, string Reason, Guid? ReasonItemId = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:orders:write";
}
