using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Organizations.Commands.UpdateOrganization;

public sealed record UpdateOrganizationCommand(
    Guid Id,
    string Name,
    string? ArabicName,
    string? LegalName,
    string? Country) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:organizations:write";
}
