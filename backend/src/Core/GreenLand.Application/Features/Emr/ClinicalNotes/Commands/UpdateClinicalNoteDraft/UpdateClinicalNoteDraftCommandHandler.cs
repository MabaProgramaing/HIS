using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.UpdateClinicalNoteDraft;

public sealed class UpdateClinicalNoteDraftCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateClinicalNoteDraftCommand, Result>
{
    public async Task<Result> Handle(UpdateClinicalNoteDraftCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicalNote>();

        var note = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (note is null)
            return Result.Failure(Error.NotFound("ClinicalNote.NotFound", $"Clinical note '{request.Id}' was not found."));

        try
        {
            note.UpdateDraftContent(request.Title, request.NoteText, request.StructuredDataJson);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("ClinicalNote.InvalidStatus", ex.Message));
        }

        repository.Update(note);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
