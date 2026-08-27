using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.SignClinicalNote;

public sealed class SignClinicalNoteCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SignClinicalNoteCommand, Result>
{
    public async Task<Result> Handle(SignClinicalNoteCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<ClinicalNote>();

        var note = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (note is null)
            return Result.Failure(Error.NotFound("ClinicalNote.NotFound", $"Clinical note '{request.Id}' was not found."));

        try
        {
            note.Sign(currentUser.UserId.Value, dateTimeProvider.UtcNow);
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
