using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Commands.AcknowledgeCriticalLabResult;

public sealed record AcknowledgeCriticalLabResultCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:lab-results:write";
}
