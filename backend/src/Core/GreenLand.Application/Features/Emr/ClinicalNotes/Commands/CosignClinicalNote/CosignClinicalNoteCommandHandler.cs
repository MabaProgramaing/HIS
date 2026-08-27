using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.CosignClinicalNote;

public sealed class CosignClinicalNoteCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CosignClinicalNoteCommand, Result>
{
    public async Task<Result> Handle(CosignClinicalNoteCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<ClinicalNote>();

        var note = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (note is null)
            return Result.Failure(Error.NotFound("ClinicalNote.NotFound", $"Clinical note '{request.Id}' was not found."));

        try
        {
            note.Cosign(currentUser.UserId.Value, dateTimeProvider.UtcNow);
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
