using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.Commands.OverrideClinicalAlert;

public sealed record OverrideClinicalAlertCommand(Guid Id, string Reason, Guid? ReasonItemId = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:alerts:write";
}
