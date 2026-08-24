using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Organizations.Commands.CreateOrganization;

public sealed record CreateOrganizationCommand(
    string Code,
    string Name,
    string? ArabicName,
    string? LegalName,
    string? Country) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:organizations:write";
}
