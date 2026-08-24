using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.UpdateRisk;

public sealed record UpdateRiskCommand(Guid Id, RiskLevel RiskOfVacancy, string? Notes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:succession-planning:write";
}
