using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.RecordOnCallArrival;

public sealed record RecordOnCallArrivalCommand(Guid ActivationId, DateTimeOffset ArrivalTime, int? WorkDurationMinutes, decimal? Allowance)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:on-call:write";
}
