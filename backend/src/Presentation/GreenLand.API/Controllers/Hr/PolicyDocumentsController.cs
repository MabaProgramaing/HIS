using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.PolicyDocuments.Commands.SetPolicyDocumentActive;
using GreenLand.Application.Features.Hr.PolicyDocuments.Commands.UploadPolicyDocument;
using GreenLand.Application.Features.Hr.PolicyDocuments.Queries.AskPolicyAssistant;
using GreenLand.Application.Features.Hr.PolicyDocuments.Queries.DownloadPolicyDocument;
using GreenLand.Application.Features.Hr.PolicyDocuments.Queries.ListPolicyDocuments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/policy-documents")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PolicyDocumentsController(ISender sender) : ControllerBase
{
    private const long MaxUploadSizeBytes = 25 * 1024 * 1024;

    public sealed record ActiveRequest(bool IsActive);

    public sealed record AskRequest(string Question);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPolicyDocumentsQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DownloadPolicyDocumentQuery(id), cancellationToken);

        return result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : result.ToActionResult(this);
    }

    [HttpPost]
    [RequestSizeLimit(MaxUploadSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadSizeBytes)]
    public async Task<IActionResult> Upload(
        [FromForm] string title, [FromForm] string? category, IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "A non-empty file is required." });

        await using var content = file.OpenReadStream();

        var command = new UploadPolicyDocumentCommand(title, category, content, file.FileName, file.ContentType);
        var result = await sender.Send(command, cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] ActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetPolicyDocumentActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("ask")]
    public async Task<IActionResult> Ask([FromBody] AskRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AskPolicyAssistantQuery(request.Question), cancellationToken);
        return result.ToActionResult(this);
    }
}
