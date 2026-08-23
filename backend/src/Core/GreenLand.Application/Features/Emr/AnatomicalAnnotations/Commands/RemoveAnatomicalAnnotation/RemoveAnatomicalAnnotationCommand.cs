using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.AnatomicalAnnotations.Commands.RemoveAnatomicalAnnotation;

public sealed record RemoveAnatomicalAnnotationCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:anatomical-findings:write";
}
