using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Candidates.Commands.AddCandidateEducation;
using GreenLand.Application.Features.Hr.Candidates.Commands.AddCandidateEmploymentHistory;
using GreenLand.Application.Features.Hr.Candidates.Commands.CreateCandidate;
using GreenLand.Application.Features.Hr.Candidates.Commands.DeleteCandidateDocument;
using GreenLand.Application.Features.Hr.Candidates.Commands.SetCandidateBlacklisted;
using GreenLand.Application.Features.Hr.Candidates.Commands.UpdateCandidate;
using GreenLand.Application.Features.Hr.Candidates.Commands.UploadCandidateDocument;
using GreenLand.Application.Features.Hr.Candidates.Queries.DownloadCandidateDocument;
using GreenLand.Application.Features.Hr.Candidates.Queries.FindDuplicateCandidates;
using GreenLand.Application.Features.Hr.Candidates.Queries.GenerateCvExtraction;
using GreenLand.Application.Features.Hr.Candidates.Queries.GetCandidateById;
using GreenLand.Application.Features.Hr.Candidates.Queries.ListCandidates;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/candidates")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class CandidatesController(ISender sender) : ControllerBase
{
    private const long MaxUploadSizeBytes = 25 * 1024 * 1024;

    public sealed record BlacklistRequest(bool Blacklisted, string? Reason);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] RecruitmentSource? recruitmentSource,
        [FromQuery] bool? isActive,
        [FromQuery] bool? isBlacklisted,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListCandidatesQuery(search, recruitmentSource, isActive, isBlacklisted, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCandidateByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/cv-extraction")]
    public async Task<IActionResult> GenerateCvExtraction(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GenerateCvExtractionQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/duplicate-candidates")]
    public async Task<IActionResult> FindDuplicateCandidates(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FindDuplicateCandidatesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("duplicate-candidates")]
    public async Task<IActionResult> ProbeDuplicateCandidates(
        [FromQuery] string? nationalId, [FromQuery] string? passportNumber, [FromQuery] string? firstName,
        [FromQuery] string? lastName, [FromQuery] DateOnly? dateOfBirth, [FromQuery] string? phone, [FromQuery] string? email,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new FindDuplicateCandidatesQuery(null, nationalId, passportNumber, firstName, lastName, dateOfBirth, phone, email),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateCandidateCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateCandidateCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/blacklist")]
    public async Task<IActionResult> Blacklist(Guid id, [FromBody] BlacklistRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetCandidateBlacklistedCommand(id, request.Blacklisted, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/education")]
    [Idempotent]
    public async Task<IActionResult> AddEducation(Guid id, [FromBody] AddCandidateEducationCommand command, CancellationToken cancellationToken)
    {
        if (id != command.CandidateId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/employment-history")]
    [Idempotent]
    public async Task<IActionResult> AddEmploymentHistory(Guid id, [FromBody] AddCandidateEmploymentHistoryCommand command, CancellationToken cancellationToken)
    {
        if (id != command.CandidateId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/documents")]
    [RequestSizeLimit(MaxUploadSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadSizeBytes)]
    public async Task<IActionResult> UploadDocument(
        Guid id, [FromForm] CandidateDocumentType documentType, IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length == 0)
            return BadRequest(new { error = "A non-empty file is required." });

        await using var content = file.OpenReadStream();

        var command = new UploadCandidateDocumentCommand(id, documentType, content, file.FileName, file.ContentType);
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpGet("documents/{documentId:guid}/download")]
    public async Task<IActionResult> DownloadDocument(Guid documentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DownloadCandidateDocumentQuery(documentId), cancellationToken);

        return result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : result.ToActionResult(this);
    }

    [HttpDelete("documents/{documentId:guid}")]
    public async Task<IActionResult> DeleteDocument(Guid documentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteCandidateDocumentCommand(documentId), cancellationToken);
        return result.ToActionResult(this);
    }
}
