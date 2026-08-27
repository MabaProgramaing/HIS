namespace GreenLand.Application.Features.Emr.AnatomicalAnnotations.DTOs;

public sealed record AnatomicalAnnotationDto(
    Guid Id,
    Guid AnatomicalFindingId,
    string BodyMapView,
    decimal CoordinateX,
    decimal CoordinateY,
    string? RegionId);
