using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.Documents.Commands.DeleteEmployeeDocument;
using GreenLand.Application.Features.Hr.Documents.Commands.UploadEmployeeDocument;
using GreenLand.Application.Features.Hr.Documents.Commands.VerifyEmployeeDocument;
using GreenLand.Application.Features.Hr.Documents.Queries.DownloadEmployeeDocument;
using GreenLand.Application.Features.Hr.Documents.Queries.GenerateDocumentOcrExtraction;
using GreenLand.Application.Features.Hr.Documents.Queries.GetEmployeeDocumentById;
using GreenLand.Application.Features.Hr.Documents.Queries.GetExpiringDocuments;
using GreenLand.Application.Features.Hr.Documents.Queries.ListEmployeeDocuments;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/employee-documents")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class EmployeeDocumentsController(ISender sender) : ControllerBase
{
    private const long MaxUploadSizeBytes = 25 * 1024 * 1024;

    public sealed record VerifyRequest(DocumentVerificationStatus Status, string? Notes);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId,
        [FromQuery] DocumentType? documentType,
        [FromQuery] bool currentVersionOnly,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListEmployeeDocumentsQuery(
            employeeId, documentType, currentVersionOnly, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("expiring")]
    public async Task<IActionResult> Expiring(
        [FromQuery] int daysAhead, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new GetExpiringDocumentsQuery(daysAhead == 0 ? 30 : daysAhead, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEmployeeDocumentByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DownloadEmployeeDocumentQuery(id), cancellationToken);

        return result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : result.ToActionResult(this);
    }

    [HttpPost("ocr-extract")]
    [RequestSizeLimit(MaxUploadSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadSizeBytes)]
    public async Task<IActionResult> GenerateOcrExtraction(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "A non-empty file is required." });

        await using var content = file.OpenReadStream();

        var result = await sender.Send(new GenerateDocumentOcrExtractionQuery(content, file.ContentType), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [RequestSizeLimit(MaxUploadSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadSizeBytes)]
    public async Task<IActionResult> Upload(
        [FromForm] Guid employeeId,
        [FromForm] DocumentType documentType,
        [FromForm] string? documentNumber,
        [FromForm] DateOnly? issueDate,
        [FromForm] DateOnly? expiryDate,
        [FromForm] string? issuer,
        [FromForm] string? country,
        [FromForm] ConfidentialityLevel confidentialityLevel,
        [FromForm] string? relatedEntityType,
        [FromForm] Guid? relatedEntityId,
        [FromForm] Guid? supersedesDocumentId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file.Length == 0)
            return BadRequest(new { error = "A non-empty file is required." });

        await using var content = file.OpenReadStream();

        var command = new UploadEmployeeDocumentCommand(
            employeeId, documentType, documentNumber, issueDate, expiryDate, issuer, country, confidentialityLevel,
            relatedEntityType, relatedEntityId, supersedesDocumentId, content, file.FileName, file.ContentType);

        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/verify")]
    public async Task<IActionResult> Verify(Guid id, [FromBody] VerifyRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VerifyEmployeeDocumentCommand(id, request.Status, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteEmployeeDocumentCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
