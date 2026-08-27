using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.CarePlans.Commands.CloseCarePlan;

public sealed record CloseCarePlanCommand(Guid Id, CarePlanStatus Status, string? Outcome) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:care-plans:write";
}
