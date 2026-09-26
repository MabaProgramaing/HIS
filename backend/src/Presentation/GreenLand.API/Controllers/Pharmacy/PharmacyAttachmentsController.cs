using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Attachments;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Documents attached to pharmacy records (spec §44; HIS-092): metadata here, bytes in the shared
/// file store, versioned by supersession, and every download recorded.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/attachments")]
public sealed class PharmacyAttachmentsController(ISender sender) : ControllerBase
{
    /// <summary>What is attached to one record. Classifications the caller may not see are left out.</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] PharmacyAttachmentOwner ownerType,
        [FromQuery] Guid ownerId,
        [FromQuery] bool includeSuperseded,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new PharmacyAttachmentsQuery(ownerType, ownerId, includeSuperseded), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>
    /// Attaches a document, or replaces one with a new version. Multipart, because the alternative is
    /// a base64 payload in JSON that doubles the bytes on the wire for no gain.
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(PharmacyAttachmentAccess.MaxFileSizeBytes + 4096)]
    public async Task<IActionResult> Upload([FromForm] UploadAttachmentRequest request, CancellationToken cancellationToken)
    {
        if (request.File is null || request.File.Length == 0)
            return BadRequest(new { title = "PharmacyAttachment.Empty", detail = "An empty file is not a document." });

        using var buffer = new MemoryStream();
        await request.File.CopyToAsync(buffer, cancellationToken);

        var result = await sender.Send(
            new UploadPharmacyAttachmentCommand(
                request.OwnerType,
                request.OwnerId,
                request.Classification,
                request.File.FileName,
                request.File.ContentType,
                buffer.ToArray(),
                request.ReplacesAttachmentId,
                request.EffectiveDate,
                request.Description),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Reads an attachment back. The download is recorded, and the bytes are hashed against what was stored.</summary>
    [HttpGet("{id:guid}/content")]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DownloadPharmacyAttachmentCommand(id), cancellationToken);

        if (result.IsFailure)
            return result.ToActionResult(this);

        var content = result.Value;

        // The verification result rides on a header so a caller sees it without parsing the body.
        // The bytes are still served: a mismatch is a fact about the store, not a reason to withhold
        // what may be the only copy of a certificate.
        Response.Headers["X-Content-Hash-Verified"] = content.HashVerified ? "true" : "false";

        return File(content.Content, content.ContentType, content.FileName);
    }

    /// <summary>Who downloaded what.</summary>
    [HttpGet("downloads")]
    public async Task<IActionResult> Downloads(
        [FromQuery] Guid? attachmentId, [FromQuery] int take, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new PharmacyAttachmentDownloadsQuery(attachmentId, take <= 0 ? 200 : take), cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed class UploadAttachmentRequest
    {
        public PharmacyAttachmentOwner OwnerType { get; set; }

        public Guid OwnerId { get; set; }

        public PharmacyAttachmentClassification Classification { get; set; }

        public IFormFile? File { get; set; }

        public Guid? ReplacesAttachmentId { get; set; }

        public DateOnly? EffectiveDate { get; set; }

        public string? Description { get; set; }
    }
}
