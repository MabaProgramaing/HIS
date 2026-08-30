using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ResignationRequests.Commands.CreateResignationRequest;

public sealed record CreateResignationRequestCommand(Guid EmployeeId, DateOnly RequestedLastWorkingDate, string? Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:resignation-requests:write";
}
