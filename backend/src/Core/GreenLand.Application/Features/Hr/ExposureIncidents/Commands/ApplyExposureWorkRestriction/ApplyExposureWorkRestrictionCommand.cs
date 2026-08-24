using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ApplyExposureWorkRestriction;

public sealed record ApplyExposureWorkRestrictionCommand(Guid Id, string Details, DateOnly StartDate, DateOnly? EndDate)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:exposure-incidents:write";
}
