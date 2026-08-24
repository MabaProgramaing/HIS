using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.AnatomicalStructures.Queries.ListAnatomicalStructures;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/anatomical-structures")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AnatomicalStructuresController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAnatomicalStructuresQuery(), cancellationToken);
        return result.ToActionResult(this);
    }
}
