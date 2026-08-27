using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.AnatomicalAnnotations.Commands.AddAnatomicalAnnotation;
using GreenLand.Application.Features.Emr.AnatomicalAnnotations.Commands.RemoveAnatomicalAnnotation;
using GreenLand.Application.Features.Emr.AnatomicalAnnotations.Queries.ListAnnotationsForView;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/anatomical-annotations")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AnatomicalAnnotationsController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}/view/{bodyMapView}")]
    public async Task<IActionResult> ListForView(Guid patientId, BodyMapView bodyMapView, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAnnotationsForViewQuery(patientId, bodyMapView), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Add(AddAnatomicalAnnotationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveAnatomicalAnnotationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
