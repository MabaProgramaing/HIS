using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalNoteTemplates.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Queries.ListClinicalNoteTemplates;

public sealed class ListClinicalNoteTemplatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListClinicalNoteTemplatesQuery, Result<IReadOnlyList<ClinicalNoteTemplateDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicalNoteTemplateDto>>> Handle(ListClinicalNoteTemplatesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ClinicalNoteTemplates.AsNoTracking().Where(t => t.IsActive);

        if (request.NoteType is not null)
            query = query.Where(t => t.NoteType == request.NoteType);

        var templates = await query
            .OrderBy(t => t.Name)
            .Select(t => new ClinicalNoteTemplateDto(
                t.Id, t.Name, t.NoteType.ToString(), t.Specialty, t.Department, t.RequiresCosignature, t.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ClinicalNoteTemplateDto>>(templates);
    }
}
