using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.CreateClinicalNoteTemplate;
using GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.PublishClinicalNoteTemplateVersion;
using GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Queries.GetActiveTemplateVersion;
using GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Queries.ListClinicalNoteTemplates;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/clinical-note-templates")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ClinicalNoteTemplatesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] ClinicalNoteType? noteType, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListClinicalNoteTemplatesQuery(noteType), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/active-version")]
    public async Task<IActionResult> GetActiveVersion(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetActiveTemplateVersionQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateClinicalNoteTemplateCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/versions")]
    public async Task<IActionResult> PublishVersion(Guid id, [FromBody] PublishTemplateVersionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishClinicalNoteTemplateVersionCommand(id, request.FieldDefinitionsJson), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record PublishTemplateVersionRequest(string FieldDefinitionsJson);
