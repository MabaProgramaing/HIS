using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Interviews.Commands.MarkInterviewNoShow;

public sealed class MarkInterviewNoShowCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<MarkInterviewNoShowCommand, Result>
{
    public async Task<Result> Handle(MarkInterviewNoShowCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Interview>();

        var interview = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (interview is null)
            return Result.Failure(Error.NotFound("Interview.NotFound", $"Interview '{request.Id}' was not found."));

        if (interview.Status is not (InterviewStatus.Scheduled or InterviewStatus.Rescheduled))
            return Result.Failure(Error.Conflict("Interview.CannotMarkNoShow", "Only a scheduled interview can be marked no-show."));

        interview.MarkNoShow();

        repository.Update(interview);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
