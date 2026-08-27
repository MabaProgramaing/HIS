using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.IntakeOutputRecords.Commands.RecordIntakeOutput;

public sealed record RecordIntakeOutputCommand(Guid PatientId, Guid EncounterId, IntakeOutputType Type, string? Category, decimal AmountMl, string? Notes, Guid? CategoryItemId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:intake-output:write";
}
