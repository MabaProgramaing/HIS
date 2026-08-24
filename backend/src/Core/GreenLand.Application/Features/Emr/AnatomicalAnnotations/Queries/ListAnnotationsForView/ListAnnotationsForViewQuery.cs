using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.AnatomicalAnnotations.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.AnatomicalAnnotations.Queries.ListAnnotationsForView;

/// <summary>All annotations for one patient + one body-map view, in one indexed query (spec §98) — renders one view of the body map in one request.</summary>
public sealed record ListAnnotationsForViewQuery(Guid PatientId, BodyMapView BodyMapView)
    : IQuery<Result<IReadOnlyList<AnatomicalAnnotationDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:anatomical-findings:read";
}
