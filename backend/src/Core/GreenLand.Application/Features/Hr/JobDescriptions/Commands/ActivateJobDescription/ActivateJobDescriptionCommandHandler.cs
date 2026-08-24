using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Commands.ActivateJobDescription;

/// <summary>Activating a new version also flips the version it supersedes to Superseded in the same transaction, mirroring ActivateContractCommandHandler (spec §19 precedent) -- the prior version stays authoritative right up until its replacement actually takes effect.</summary>
public sealed class ActivateJobDescriptionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ActivateJobDescriptionCommand, Result>
{
    public async Task<Result> Handle(ActivateJobDescriptionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<JobDescription>();

        var jobDescription = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (jobDescription is null)
            return Result.Failure(Error.NotFound("JobDescription.NotFound", $"Job description '{request.Id}' was not found."));

        if (jobDescription.Status != JobDescriptionStatus.Draft)
            return Result.Failure(Error.Conflict("JobDescription.NotDraft", "Only a draft job description can be activated."));

        if (jobDescription.SupersedesJobDescriptionId is not null)
        {
            var supersededDescription = await repository.GetByIdAsync(jobDescription.SupersedesJobDescriptionId.Value, cancellationToken);

            if (supersededDescription is not null && supersededDescription.Status == JobDescriptionStatus.Active)
            {
                supersededDescription.MarkSuperseded();
                repository.Update(supersededDescription);
            }
        }

        jobDescription.Activate();

        repository.Update(jobDescription);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
