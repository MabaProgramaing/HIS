using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.Commands.AmendClinicalNote;

public sealed class AmendClinicalNoteCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AmendClinicalNoteCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AmendClinicalNoteCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var noteRepository = unitOfWork.Repository<ClinicalNote>();

        var note = await noteRepository.GetByIdAsync(request.ClinicalNoteId, cancellationToken);

        if (note is null)
            return Result.Failure<Guid>(Error.NotFound("ClinicalNote.NotFound", $"Clinical note '{request.ClinicalNoteId}' was not found."));

        try
        {
            note.Amend(request.AmendmentType);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("ClinicalNote.InvalidStatus", ex.Message));
        }

        noteRepository.Update(note);

        var amendment = ClinicalNoteAmendment.Create(
            request.ClinicalNoteId, request.AmendmentType, request.AmendedText, request.Reason,
            currentUser.UserId.Value, dateTimeProvider.UtcNow);

        var amendmentRepository = unitOfWork.Repository<ClinicalNoteAmendment>();
        await amendmentRepository.AddAsync(amendment, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(amendment.Id);
    }
}
