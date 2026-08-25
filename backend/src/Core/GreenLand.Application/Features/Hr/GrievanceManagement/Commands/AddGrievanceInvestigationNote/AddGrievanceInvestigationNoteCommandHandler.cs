using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.AddGrievanceInvestigationNote;

/// <summary>
/// <see cref="GrievanceInvestigationNote.Create"/> has no knowledge of its parent grievance's
/// <see cref="Grievance.Status"/> -- this handler loads the grievance and prechecks it is still
/// <see cref="GrievanceStatus.UnderReview"/> before adding a note, since investigation activity should
/// never be recorded against a grievance that has not yet been assigned or has already left review.
/// </summary>
public sealed class AddGrievanceInvestigationNoteCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AddGrievanceInvestigationNoteCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddGrievanceInvestigationNoteCommand request, CancellationToken cancellationToken)
    {
        var grievance = await unitOfWork.Repository<Grievance>().GetByIdAsync(request.GrievanceId, cancellationToken);

        if (grievance is null)
            return Result.Failure<Guid>(Error.NotFound("Grievance.NotFound", $"Grievance '{request.GrievanceId}' was not found."));

        if (grievance.Status != GrievanceStatus.UnderReview)
            return Result.Failure<Guid>(Error.Conflict("Grievance.NotUnderReview", "Investigation notes can only be added while a grievance is under review."));

        var note = GrievanceInvestigationNote.Create(request.GrievanceId, request.Note, request.RecordedBy, dateTimeProvider.UtcNow);

        await unitOfWork.Repository<GrievanceInvestigationNote>().AddAsync(note, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(note.Id);
    }
}
