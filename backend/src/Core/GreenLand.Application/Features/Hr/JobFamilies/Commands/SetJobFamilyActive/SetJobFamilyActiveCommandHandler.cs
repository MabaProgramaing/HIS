using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.JobFamilies.Commands.SetJobFamilyActive;

public sealed class SetJobFamilyActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetJobFamilyActiveCommand, Result>
{
    public async Task<Result> Handle(SetJobFamilyActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<JobFamily>();

        var jobFamily = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (jobFamily is null)
            return Result.Failure(Error.NotFound("JobFamily.NotFound", $"Job family '{request.Id}' was not found."));

        if (request.IsActive)
            jobFamily.Activate();
        else
            jobFamily.Deactivate();

        repository.Update(jobFamily);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
