using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Interviews.Commands.CancelInterview;

public sealed class CancelInterviewCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CancelInterviewCommand, Result>
{
    public async Task<Result> Handle(CancelInterviewCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Interview>();

        var interview = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (interview is null)
            return Result.Failure(Error.NotFound("Interview.NotFound", $"Interview '{request.Id}' was not found."));

        if (interview.Status is InterviewStatus.Completed or InterviewStatus.Cancelled)
            return Result.Failure(Error.Conflict("Interview.AlreadyClosed", "This interview is already closed out."));

        interview.Cancel();

        repository.Update(interview);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
