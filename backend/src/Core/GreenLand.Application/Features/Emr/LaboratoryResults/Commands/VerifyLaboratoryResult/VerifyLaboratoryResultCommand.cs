using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Commands.VerifyLaboratoryResult;

public sealed record VerifyLaboratoryResultCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:lab-results:write";
}
