using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Jobs.Commands.SetJobActive;

public sealed class SetJobActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetJobActiveCommand, Result>
{
    public async Task<Result> Handle(SetJobActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Job>();

        var job = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (job is null)
            return Result.Failure(Error.NotFound("Job.NotFound", $"Job '{request.Id}' was not found."));

        if (request.IsActive)
            job.Activate();
        else
            job.Deactivate();

        repository.Update(job);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
