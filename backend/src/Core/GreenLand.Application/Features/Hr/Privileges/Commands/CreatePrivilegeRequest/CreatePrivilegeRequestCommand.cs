using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.CreatePrivilegeRequest;

public sealed record CreatePrivilegeRequestCommand(
    Guid EmployeeId, Guid ClinicalPrivilegeId, PrivilegeType PrivilegeType, string Justification, string? SupportingEvidence)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:write";
}
