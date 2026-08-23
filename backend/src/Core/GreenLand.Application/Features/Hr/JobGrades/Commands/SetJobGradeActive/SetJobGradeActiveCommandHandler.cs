using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.JobGrades.Commands.SetJobGradeActive;

public sealed class SetJobGradeActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetJobGradeActiveCommand, Result>
{
    public async Task<Result> Handle(SetJobGradeActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<JobGrade>();

        var jobGrade = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (jobGrade is null)
            return Result.Failure(Error.NotFound("JobGrade.NotFound", $"Job grade '{request.Id}' was not found."));

        if (request.IsActive)
            jobGrade.Activate();
        else
            jobGrade.Deactivate();

        repository.Update(jobGrade);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
