using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.CarePlans.Commands.RecordCarePlanProgress;

public sealed record RecordCarePlanProgressCommand(Guid Id, string Progress) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:care-plans:write";
}
