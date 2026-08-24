using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PreEmployment.Commands.InitiatePreEmploymentChecks;

/// <summary>Seeds the standard set of mandatory pre-employment checks (spec §17) for an application, once, so each can then be resolved independently.</summary>
public sealed class InitiatePreEmploymentChecksCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<InitiatePreEmploymentChecksCommand, Result>
{
    public async Task<Result> Handle(InitiatePreEmploymentChecksCommand request, CancellationToken cancellationToken)
    {
        var applicationExists = await dbContext.JobApplications.AsNoTracking().AnyAsync(a => a.Id == request.ApplicationId, cancellationToken);

        if (!applicationExists)
            return Result.Failure(Error.Validation("Application.NotFound", $"Application '{request.ApplicationId}' was not found."));

        var alreadyInitiated = await dbContext.PreEmploymentChecks.AsNoTracking().AnyAsync(c => c.ApplicationId == request.ApplicationId, cancellationToken);

        if (alreadyInitiated)
            return Result.Failure(Error.Conflict("PreEmployment.AlreadyInitiated", "Pre-employment checks have already been initiated for this application."));

        var repository = unitOfWork.Repository<PreEmploymentCheck>();

        foreach (var checkType in Enum.GetValues<PreEmploymentCheckType>())
        {
            await repository.AddAsync(PreEmploymentCheck.Create(request.ApplicationId, checkType), cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
