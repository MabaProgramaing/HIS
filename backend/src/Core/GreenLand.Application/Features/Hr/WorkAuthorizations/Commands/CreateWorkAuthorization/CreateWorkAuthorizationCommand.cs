using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Commands.CreateWorkAuthorization;

public sealed record CreateWorkAuthorizationCommand(
    Guid EmployeeId,
    WorkAuthorizationType AuthorizationType,
    string DocumentNumber,
    string IssuingAuthority,
    string? SponsorName,
    DateOnly? IssueDate,
    DateOnly? ExpirationDate,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:work-authorizations:write";
}
