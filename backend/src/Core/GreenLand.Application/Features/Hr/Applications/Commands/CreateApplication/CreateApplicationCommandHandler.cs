using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Applications.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Applications.Commands.CreateApplication;

public sealed class CreateApplicationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateApplicationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateApplicationCommand request, CancellationToken cancellationToken)
    {
        var candidate = await dbContext.Candidates.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CandidateId, cancellationToken);

        if (candidate is null)
            return Result.Failure<Guid>(Error.Validation("Application.InvalidCandidate", "The specified candidate does not exist."));

        if (candidate.IsBlacklisted)
            return Result.Failure<Guid>(Error.Conflict("Application.CandidateBlacklisted", "This candidate is blacklisted and cannot be applied against a requisition."));

        var requisition = await dbContext.RecruitmentRequisitions.AsNoTracking().FirstOrDefaultAsync(r => r.Id == request.RequisitionId, cancellationToken);

        if (requisition is null)
            return Result.Failure<Guid>(Error.Validation("Application.InvalidRequisition", "The specified requisition does not exist."));

        if (requisition.Status is not (RequisitionStatus.Published or RequisitionStatus.OnHold))
            return Result.Failure<Guid>(Error.Conflict("Application.RequisitionNotOpen", "Candidates can only apply to a published requisition."));

        var duplicateExists = await dbContext.JobApplications.AsNoTracking()
            .AnyAsync(a => a.CandidateId == request.CandidateId && a.RequisitionId == request.RequisitionId && a.IsActive, cancellationToken);

        if (duplicateExists)
            return Result.Failure<Guid>(Error.Conflict("Application.Duplicate", "This candidate already has an active application against this requisition."));

        var repository = unitOfWork.Repository<JobApplication>();

        // Last 8 chars, not first -- a version-7 GUID's leading chars are a millisecond timestamp that stays
        // identical for ~65 seconds, which would collide for two applications created moments apart.
        var applicationNumber = $"APP-{dateTimeProvider.UtcNow:yyyyMMdd}-{Guid.CreateVersion7().ToString()[^8..]}".ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new ApplicationByNumberSpec(applicationNumber), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Application.NumberTaken", $"Application number '{applicationNumber}' is already in use."));

        var application = JobApplication.Create(applicationNumber, request.CandidateId, request.RequisitionId, dateTimeProvider.UtcNow);

        await repository.AddAsync(application, cancellationToken);

        var history = ApplicationStageHistory.Create(application.Id, null, ApplicationStage.Applied, dateTimeProvider.UtcNow, null, null);
        await unitOfWork.Repository<ApplicationStageHistory>().AddAsync(history, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(application.Id);
    }
}
