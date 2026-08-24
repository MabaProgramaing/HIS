using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Interviews.Commands.SubmitScorecard;

/// <summary>One row per panelist per interview -- resubmitting replaces that panelist's prior scorecard rather than adding a duplicate.</summary>
public sealed class SubmitScorecardCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SubmitScorecardCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SubmitScorecardCommand request, CancellationToken cancellationToken)
    {
        var interview = await dbContext.Interviews.AsNoTracking().FirstOrDefaultAsync(i => i.Id == request.InterviewId, cancellationToken);

        if (interview is null)
            return Result.Failure<Guid>(Error.Validation("Scorecard.InvalidInterview", "The specified interview does not exist."));

        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("Scorecard.InvalidEmployee", "The specified panelist does not exist."));

        var repository = unitOfWork.Repository<InterviewScorecard>();

        var existing = await dbContext.InterviewScorecards
            .FirstOrDefaultAsync(s => s.InterviewId == request.InterviewId && s.EmployeeId == request.EmployeeId, cancellationToken);

        if (existing is not null)
            await repository.SoftDeleteAsync(existing.Id, cancellationToken);

        var scorecard = InterviewScorecard.Create(
            request.InterviewId, request.EmployeeId, request.TechnicalScore, request.BehavioralScore, request.ClinicalScore,
            request.OverallScore, request.Comments, request.Recommendation, dateTimeProvider.UtcNow);

        await repository.AddAsync(scorecard, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(scorecard.Id);
    }
}
