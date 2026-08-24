using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.CreateClinicalPrivilege;

public sealed record CreateClinicalPrivilegeCommand(
    string Code, string Name, string? Description, string? Specialty, CredentialCategory? RequiredCredentialCategory)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:write";
}
