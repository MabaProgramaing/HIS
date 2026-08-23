using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Diagnoses.Commands.UpdateDiagnosisStatus;

public sealed record UpdateDiagnosisStatusCommand(Guid Id, DiagnosisStatus Status) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:diagnoses:write";
}
