using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.SubmitRosterPeriodForApproval;

public sealed record SubmitRosterPeriodForApprovalCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:write";
}
