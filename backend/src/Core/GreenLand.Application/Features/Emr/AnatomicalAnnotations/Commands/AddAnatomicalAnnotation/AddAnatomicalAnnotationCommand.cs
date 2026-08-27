using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.AnatomicalAnnotations.Commands.AddAnatomicalAnnotation;

public sealed record AddAnatomicalAnnotationCommand(
    Guid AnatomicalFindingId, BodyMapView BodyMapView, decimal CoordinateX, decimal CoordinateY, string? RegionId)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:anatomical-findings:write";
}
