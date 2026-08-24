using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.ClinicalDocuments.Commands.UploadDocument;
using GreenLand.Application.Features.Emr.ClinicalDocuments.Commands.VerifyDocument;
using GreenLand.Application.Features.Emr.ClinicalDocuments.Queries.GetDocumentContent;
using GreenLand.Application.Features.Emr.ClinicalDocuments.Queries.ListDocumentsForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/documents")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ClinicalDocumentsController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId,
        [FromQuery] ClinicalDocumentType? documentType,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListDocumentsForPatientQuery(patientId, documentType, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/content")]
    public async Task<IActionResult> GetContent(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDocumentContentQuery(id), cancellationToken);

        if (result.IsFailure)
            return result.ToActionResult(this);

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HttpPost]
    [RequestSizeLimit(30_000_000)]
    public async Task<IActionResult> Upload([FromForm] UploadDocumentRequest request, CancellationToken cancellationToken)
    {
        if (request.File.Length == 0)
            return BadRequest("A non-empty file is required.");

        await using var content = new MemoryStream();
        await request.File.CopyToAsync(content, cancellationToken);
        content.Position = 0;

        var command = new UploadDocumentCommand(
            request.PatientId,
            content,
            request.File.FileName,
            request.File.ContentType,
            request.File.Length,
            request.DocumentType,
            request.EncounterId,
            request.DocumentDate,
            request.SourceFacility,
            request.SourceProvider,
            request.Department,
            request.Description,
            request.ConfidentialityLevel,
            request.DiagnosisId,
            request.RelatedEntityType,
            request.RelatedEntityId);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/verify")]
    public async Task<IActionResult> Verify(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VerifyDocumentCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed class UploadDocumentRequest
{
    public Guid PatientId { get; init; }

    public IFormFile File { get; init; } = null!;

    public ClinicalDocumentType DocumentType { get; init; }

    public Guid? EncounterId { get; init; }

    public DateOnly? DocumentDate { get; init; }

    public string? SourceFacility { get; init; }

    public string? SourceProvider { get; init; }

    public string? Department { get; init; }

    public string? Description { get; init; }

    public DocumentConfidentialityLevel ConfidentialityLevel { get; init; } = DocumentConfidentialityLevel.Normal;

    public Guid? DiagnosisId { get; init; }

    public string? RelatedEntityType { get; init; }

    public Guid? RelatedEntityId { get; init; }
}
