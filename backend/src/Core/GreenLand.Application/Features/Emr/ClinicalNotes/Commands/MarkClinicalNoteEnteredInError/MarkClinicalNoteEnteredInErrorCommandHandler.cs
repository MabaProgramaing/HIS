using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.MarkClinicalNoteEnteredInError;

/// <summary>Permission-gated the same as signing (emr:clinical-notes:sign) -- retracting a finalized note is as high-trust an action as finalizing one (spec §81/§84 "high-risk operation" pattern).</summary>
public sealed class MarkClinicalNoteEnteredInErrorCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<MarkClinicalNoteEnteredInErrorCommand, Result>
{
    public async Task<Result> Handle(MarkClinicalNoteEnteredInErrorCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicalNote>();

        var note = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (note is null)
            return Result.Failure(Error.NotFound("ClinicalNote.NotFound", $"Clinical note '{request.Id}' was not found."));

        note.MarkEnteredInError(request.Reason);

        repository.Update(note);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
