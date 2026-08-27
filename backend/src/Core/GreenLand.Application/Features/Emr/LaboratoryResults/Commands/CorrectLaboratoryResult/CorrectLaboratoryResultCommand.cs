using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Commands.CorrectLaboratoryResult;

public sealed record CorrectLaboratoryResultCommand(
    Guid Id, decimal? NumericResult, string? TextResult, bool AbnormalFlag, bool CriticalFlag, string? Interpretation, string? Comments)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:lab-results:write";
}
