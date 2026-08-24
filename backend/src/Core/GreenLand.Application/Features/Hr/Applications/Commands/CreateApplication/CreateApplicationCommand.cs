using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Applications.Commands.CreateApplication;

public sealed record CreateApplicationCommand(Guid CandidateId, Guid RequisitionId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:applications:write";
}
