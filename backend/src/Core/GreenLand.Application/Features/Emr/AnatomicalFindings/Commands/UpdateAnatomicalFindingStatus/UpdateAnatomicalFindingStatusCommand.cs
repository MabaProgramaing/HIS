using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.UpdateAnatomicalFindingStatus;

public sealed record UpdateAnatomicalFindingStatusCommand(Guid Id, FindingClinicalStatus Status, DateOnly? ResolutionDate)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:anatomical-findings:write";
}
