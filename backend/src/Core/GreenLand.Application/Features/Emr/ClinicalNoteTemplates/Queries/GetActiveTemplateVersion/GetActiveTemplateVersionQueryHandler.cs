using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNoteTemplates.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Queries.GetActiveTemplateVersion;

public sealed class GetActiveTemplateVersionQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetActiveTemplateVersionQuery, Result<ClinicalNoteTemplateVersionDto>>
{
    public async Task<Result<ClinicalNoteTemplateVersionDto>> Handle(GetActiveTemplateVersionQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.ClinicalNoteTemplateVersions.AsNoTracking()
            .Where(v => v.ClinicalNoteTemplateId == request.ClinicalNoteTemplateId && v.IsActive)
            .Select(v => new ClinicalNoteTemplateVersionDto(
                v.Id, v.ClinicalNoteTemplateId, v.VersionNumber, v.FieldDefinitionsJson, v.PublishedAt, v.IsActive))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<ClinicalNoteTemplateVersionDto>(Error.NotFound(
                "ClinicalNoteTemplateVersion.NotFound", $"No active version found for template '{request.ClinicalNoteTemplateId}'."))
            : Result.Success(dto);
    }
}
