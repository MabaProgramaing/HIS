using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ServiceBreaks.Commands.CreateServiceBreak;

/// <summary>HR-recorded service break (spec §187), e.g. an approved unpaid leave of absence. The rehire
/// gap itself is auto-created by <c>RehireEmployeeCommand</c>, not this command.</summary>
public sealed record CreateServiceBreakCommand(
    Guid EmployeeId,
    DateOnly BreakStart,
    DateOnly? BreakEnd,
    string Reason,
    bool CountsAgainstSeniority,
    bool CountsAgainstLeave,
    bool CountsAgainstBenefits,
    bool CountsAgainstEndOfService,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:service-breaks:write";
}
