using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.PublishRosterPeriod;

/// <summary>Spec §40: "Before publishing a roster, detect [conflicts]." Refuses to publish while any
/// unresolved <see cref="RosterConflictSeverity.Blocking"/> finding exists for the period -- run
/// <c>DetectRosterConflictsCommand</c> first so the check reflects the roster's current state.</summary>
public sealed class PublishRosterPeriodCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PublishRosterPeriodCommand, Result>
{
    public async Task<Result> Handle(PublishRosterPeriodCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RosterPeriod>();
        var period = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (period is null)
            return Result.Failure(Error.NotFound("RosterPeriod.NotFound", $"Roster period '{request.Id}' was not found."));

        if (period.Status is not (RosterPeriodStatus.Approval or RosterPeriodStatus.Modified))
            return Result.Failure(Error.Conflict("RosterPeriod.CannotPublish", "Only a roster pending approval or with pending modifications can be published."));

        var blockingConflictCount = await dbContext.RosterConflicts.AsNoTracking()
            .CountAsync(c => c.RosterPeriodId == request.Id && c.Severity == RosterConflictSeverity.Blocking && c.ResolvedAt == null, cancellationToken);

        if (blockingConflictCount > 0)
            return Result.Failure(Error.Conflict(
                "RosterPeriod.HasBlockingConflicts",
                $"This roster has {blockingConflictCount} unresolved blocking conflict(s) and cannot be published. Run conflict detection and resolve them first."));

        period.Publish(dateTimeProvider.UtcNow);
        repository.Update(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
