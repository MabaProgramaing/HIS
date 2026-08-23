using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.CreateClinicalNoteDraft;

public sealed class CreateClinicalNoteDraftCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateClinicalNoteDraftCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateClinicalNoteDraftCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var encounter = await dbContext.Encounters.AsNoTracking()
            .Where(e => e.Id == request.EncounterId)
            .Select(e => new { e.PatientId })
            .FirstOrDefaultAsync(cancellationToken);

        if (encounter is null)
            return Result.Failure<Guid>(Error.NotFound("Encounter.NotFound", $"Encounter '{request.EncounterId}' was not found."));

        if (encounter.PatientId != request.PatientId)
            return Result.Failure<Guid>(Error.Validation(
                "ClinicalNote.EncounterPatientMismatch", "The specified encounter does not belong to this patient."));

        if (request.TemplateVersionId is not null)
        {
            var versionExists = await dbContext.ClinicalNoteTemplateVersions.AsNoTracking()
                .AnyAsync(v => v.Id == request.TemplateVersionId, cancellationToken);

            if (!versionExists)
                return Result.Failure<Guid>(Error.Validation(
                    "ClinicalNote.InvalidTemplateVersion", "The specified template version does not exist."));
        }

        var note = ClinicalNote.Create(
            request.PatientId,
            request.EncounterId,
            request.NoteType,
            request.Title,
            request.NoteText,
            currentUser.UserId.Value,
            dateTimeProvider.UtcNow,
            request.TemplateVersionId,
            request.StructuredDataJson);

        var repository = unitOfWork.Repository<ClinicalNote>();
        await repository.AddAsync(note, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(note.Id);
    }
}
