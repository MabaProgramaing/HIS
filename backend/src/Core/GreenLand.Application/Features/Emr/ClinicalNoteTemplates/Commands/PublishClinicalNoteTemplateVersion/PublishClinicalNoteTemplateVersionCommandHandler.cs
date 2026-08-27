using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.PublishClinicalNoteTemplateVersion;

public sealed class PublishClinicalNoteTemplateVersionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PublishClinicalNoteTemplateVersionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(PublishClinicalNoteTemplateVersionCommand request, CancellationToken cancellationToken)
    {
        var templateExists = await dbContext.ClinicalNoteTemplates.AsNoTracking()
            .AnyAsync(t => t.Id == request.ClinicalNoteTemplateId, cancellationToken);

        if (!templateExists)
            return Result.Failure<Guid>(Error.NotFound(
                "ClinicalNoteTemplate.NotFound", $"Clinical note template '{request.ClinicalNoteTemplateId}' was not found."));

        var repository = unitOfWork.Repository<ClinicalNoteTemplateVersion>();

        var previousActive = await dbContext.ClinicalNoteTemplateVersions
            .Where(v => v.ClinicalNoteTemplateId == request.ClinicalNoteTemplateId && v.IsActive)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefaultAsync(cancellationToken);

        var nextVersionNumber = (previousActive?.VersionNumber ?? 0) + 1;

        // previousActive was fetched via the tracked dbContext (not AsNoTracking), so mutating it
        // directly is enough -- SaveChangesAsync below picks it up without a redundant
        // repository.Update() call, which would risk double-tracking it (see PROGRESS.md decision #6).
        previousActive?.Supersede();

        var version = ClinicalNoteTemplateVersion.Create(
            request.ClinicalNoteTemplateId, nextVersionNumber, request.FieldDefinitionsJson, dateTimeProvider.UtcNow);

        await repository.AddAsync(version, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(version.Id);
    }
}
