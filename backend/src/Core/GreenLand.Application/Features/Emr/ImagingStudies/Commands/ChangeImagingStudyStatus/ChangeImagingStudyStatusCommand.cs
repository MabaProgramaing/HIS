using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ImagingStudies.Commands.ChangeImagingStudyStatus;

public sealed record ChangeImagingStudyStatusCommand(Guid Id, ImagingStudyStatus TargetStatus) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:imaging:write";
}
