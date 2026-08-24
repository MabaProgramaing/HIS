using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.LinkAnatomicalFindingDiagnosis;

public sealed record LinkAnatomicalFindingDiagnosisCommand(Guid Id, Guid? SuspectedDiagnosisId, Guid? ConfirmedDiagnosisId)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:anatomical-findings:write";
}
