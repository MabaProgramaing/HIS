using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.CloseExposureIncident;

/// <summary>
/// Mirrors <c>ClosePlanCommandHandler</c>'s shape: independently loads the <see cref="ExposureFollowUpTest"/>
/// children to answer the "any pending follow-up test?" question <see cref="ExposureIncident.Close"/> itself
/// cannot -- it holds no reference to them.
/// </summary>
public sealed class CloseExposureIncidentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CloseExposureIncidentCommand, Result>
{
    public async Task<Result> Handle(CloseExposureIncidentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ExposureIncident>();
        var incident = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (incident is null)
            return Result.Failure(Error.NotFound("ExposureIncident.NotFound", $"Exposure incident '{request.Id}' was not found."));

        if (incident.Status != ExposureIncidentStatus.UnderManagement)
            return Result.Failure(Error.Conflict("ExposureIncident.NotUnderManagement", "Only an incident under management can be closed."));

        if (incident.ClearedAt is null)
            return Result.Failure(Error.Conflict("ExposureIncident.NotCleared", "This incident must be cleared for duty before it can be closed."));

        var hasPendingFollowUpTests = await dbContext.ExposureFollowUpTests.AsNoTracking()
            .AnyAsync(t => t.ExposureIncidentId == request.Id && t.Result == null, cancellationToken);

        if (hasPendingFollowUpTests)
            return Result.Failure(Error.Conflict("ExposureIncident.PendingFollowUpTests", "Cannot close an incident while a follow-up test result is still pending."));

        incident.Close(request.ClosureNotes, hasPendingFollowUpTests, dateTimeProvider.UtcNow);
        repository.Update(incident);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
