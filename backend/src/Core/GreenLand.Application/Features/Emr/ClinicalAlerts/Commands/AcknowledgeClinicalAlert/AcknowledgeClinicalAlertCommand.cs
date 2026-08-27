using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.Commands.AcknowledgeClinicalAlert;

public sealed record AcknowledgeClinicalAlertCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:alerts:write";
}
